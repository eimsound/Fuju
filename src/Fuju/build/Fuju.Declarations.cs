// The tasks that carry a component's declarations to the systems (Fuju.Declarations.targets): reading the
// declaration attributes of src/Fuju/Platform/Declarations.cs from the assemblies an executable references, writing
// the usage descriptions into Info.plist entries, and merging entitlements. Compiled by MSBuild's
// RoslynCodeTaskFactory; only the base class library is used, and System.Reflection.MetadataLoadContext, which ships
// beside MSBuild, through reflection, so that the task compiles against the factory's references. The test project
// (tests/Fuju.Packaging.Tests) compiles this file with FUJU_PACKAGING_TESTS, which leaves out the task classes and
// keeps the writers.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;
#if !FUJU_PACKAGING_TESTS
using System.Reflection;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
#endif

namespace Fuju.Build
{
#if !FUJU_PACKAGING_TESTS
    /// <summary>
    /// Reads the declaration attributes (Fuju.Platform.*Attribute on an assembly) of the given assemblies: one item per
    /// declaration, its value as the item, its Kind (the attribute's name without "Attribute") and its Source (the
    /// assembly's name) as metadata.
    /// </summary>
    public sealed class FujuReadDeclarations : Task
    {
        [Required] public ITaskItem[] Assemblies { get; set; } = Array.Empty<ITaskItem>();

        /// <summary>Every assembly referenced, the framework's too, which resolve the attributes' types; none read.</summary>
        public ITaskItem[] References { get; set; } = Array.Empty<ITaskItem>();

        [Output] public ITaskItem[] Declarations { get; set; } = Array.Empty<ITaskItem>();

        public override bool Execute()
        {
            var found = new List<ITaskItem>();
            Assembly loader;
            try
            {
                loader = Assembly.Load("System.Reflection.MetadataLoadContext");
            }
            catch (IOException)
            {
                Log.LogWarning("Fuju: System.Reflection.MetadataLoadContext is not beside MSBuild, so the components' declarations (usage descriptions, entitlements, Flatpak permissions) were not read.");
                return true;
            }

            // The references resolve each other and the core library, one file per assembly name (an assembly loaded
            // twice into one context fails); the running runtime's assemblies only where nothing else is given.
            var paths = new List<string>();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ITaskItem assembly in References.Concat(Assemblies))
            {
                string path = assembly.GetMetadata("FullPath");
                if (names.Add(Path.GetFileName(path)))
                    paths.Add(path);
            }

            if (References.Length == 0)
            {
                foreach (string path in Directory.GetFiles(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "*.dll"))
                {
                    if (names.Add(Path.GetFileName(path)))
                        paths.Add(path);
                }
            }
            object resolver = Activator.CreateInstance(loader.GetType("System.Reflection.PathAssemblyResolver", true)!, new object[] { paths })!;
            Type contextType = loader.GetType("System.Reflection.MetadataLoadContext", true)!;
            var context = (IDisposable)Activator.CreateInstance(contextType, new object?[] { resolver, null })!;
            try
            {
                MethodInfo load = contextType.GetMethod("LoadFromAssemblyPath", new[] { typeof(string) })!;
                foreach (ITaskItem item in Assemblies)
                {
                    Assembly assembly;
                    try
                    {
                        assembly = (Assembly)load.Invoke(context, new object[] { item.GetMetadata("FullPath") })!;
                    }
                    catch (TargetInvocationException)
                    {
                        continue; // Not a managed assembly, or one that cannot be read: it declares nothing.
                    }

                    foreach (CustomAttributeData data in Attributes(assembly))
                    {
                        string? kind = Declaration.Kind(AttributeName(data));
                        if (kind is null || data.ConstructorArguments.Count != 1 || data.ConstructorArguments[0].Value is not string value || value.Length == 0)
                            continue;
                        var declaration = new TaskItem(value);
                        declaration.SetMetadata("Kind", kind);
                        declaration.SetMetadata("Source", assembly.GetName().Name ?? "");
                        found.Add(declaration);
                    }
                }
            }
            finally
            {
                context.Dispose();
            }

            Declarations = found.ToArray();
            return !Log.HasLoggedErrors;
        }

        private static IList<CustomAttributeData> Attributes(Assembly assembly)
        {
            try
            {
                return assembly.GetCustomAttributesData();
            }
            catch (IOException)
            {
                return Array.Empty<CustomAttributeData>(); // An attribute of an assembly not referenced here.
            }
        }

        /// <summary>The attribute's type's full name, or null where its assembly cannot be found: then it is none of ours.</summary>
        private static string? AttributeName(CustomAttributeData data)
        {
            try
            {
                return data.AttributeType.FullName;
            }
            catch (IOException)
            {
                return null;
            }
            catch (TypeLoadException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Writes the usage descriptions the application gives (FujuUsageDescription items: the key, and its Text) as
    /// Info.plist entries: into Entries (key and value elements of the top-level dictionary, for the macOS bundle's
    /// Info.plist) and, where File is set, as a whole plist (iOS's partial app manifest). Stops the build for a key a
    /// component declares (AppleUsageDescription declarations) that the application gives neither by an item nor in one
    /// of the Existing plists, and leaves out a key an Existing plist already has.
    /// </summary>
    public sealed class FujuAppleUsageDescriptions : Task
    {
        public ITaskItem[] Declared { get; set; } = Array.Empty<ITaskItem>();

        public ITaskItem[] Given { get; set; } = Array.Empty<ITaskItem>();

        /// <summary>The application's own plists (FujuInfoPlist on macOS; Info.plist and partial manifests on iOS).</summary>
        public ITaskItem[] Existing { get; set; } = Array.Empty<ITaskItem>();

        public string File { get; set; } = "";

        [Output] public string Entries { get; set; } = "";

        public override bool Execute()
        {
            var existing = new StringBuilder();
            foreach (ITaskItem plist in Existing)
            {
                string path = plist.GetMetadata("FullPath");
                if (System.IO.File.Exists(path))
                    existing.Append(System.IO.File.ReadAllText(path));
            }

            var given = Given.Select(item => new KeyValuePair<string, string>(item.ItemSpec, item.GetMetadata("Text"))).ToList();
            var declared = Declared.Select(item => new KeyValuePair<string, string>(item.ItemSpec, item.GetMetadata("Source"))).ToList();
            foreach (string problem in UsageDescriptions.Problems(declared, given, existing.ToString()))
                Log.LogError(problem);
            if (Log.HasLoggedErrors)
                return false;

            Entries = UsageDescriptions.Entries(given, existing.ToString());
            if (File.Length > 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(File))!);
                System.IO.File.WriteAllText(File, UsageDescriptions.Plist(Entries), new UTF8Encoding(false));
            }

            return true;
        }
    }

    /// <summary>
    /// Writes File: the application's entitlements (AppEntitlements, an XML plist, or none) with each declared
    /// entitlement (MacEntitlement declarations) added as true where the application does not set it.
    /// </summary>
    public sealed class FujuMacEntitlements : Task
    {
        [Required] public ITaskItem[] Declared { get; set; } = Array.Empty<ITaskItem>();

        public string AppEntitlements { get; set; } = "";

        [Required] public string File { get; set; } = "";

        public override bool Execute()
        {
            string? own = AppEntitlements.Length > 0 ? System.IO.File.ReadAllText(AppEntitlements) : null;
            string merged;
            try
            {
                merged = Entitlements.Merge(own, Declared.Select(item => item.ItemSpec));
            }
            catch (System.Xml.XmlException e)
            {
                Log.LogError("FujuCodesignEntitlements: " + AppEntitlements + " is not an XML property list (" + e.Message + "); convert it with plutil -convert xml1.");
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(File))!);
            System.IO.File.WriteAllText(File, merged, new UTF8Encoding(false));
            return true;
        }
    }
#endif

    /// <summary>The kinds of declaration, by their attributes' names.</summary>
    public static class Declaration
    {
        private static readonly string[] s_kinds = { "AppleUsageDescription", "MacEntitlement", "iOSEntitlement", "AppleFramework", "FlatpakPermission" };

        /// <summary>The kind of a declaration attribute's full name, or null for any other attribute.</summary>
        public static string? Kind(string? attributeName)
        {
            const string Prefix = "Fuju.Platform.", Suffix = "Attribute";
            if (attributeName is null || !attributeName.StartsWith(Prefix, StringComparison.Ordinal) || !attributeName.EndsWith(Suffix, StringComparison.Ordinal))
                return null;
            string kind = attributeName.Substring(Prefix.Length, attributeName.Length - Prefix.Length - Suffix.Length);
            return Array.IndexOf(s_kinds, kind) >= 0 ? kind : null;
        }
    }

    /// <summary>Info.plist entries for usage descriptions.</summary>
    public static class UsageDescriptions
    {
        /// <summary>The errors for declared keys the application gives no text for: one per key, naming its components.</summary>
        public static List<string> Problems(IEnumerable<KeyValuePair<string, string>> declared, IEnumerable<KeyValuePair<string, string>> given, string existing)
        {
            var problems = new List<string>();
            var givenKeys = new HashSet<string>(given.Where(entry => entry.Value.Trim().Length > 0).Select(entry => entry.Key), StringComparer.Ordinal);
            foreach (IGrouping<string, KeyValuePair<string, string>> key in declared.GroupBy(entry => entry.Key, StringComparer.Ordinal))
            {
                if (givenKeys.Contains(key.Key) || Has(existing, key.Key))
                    continue;
                string sources = string.Join(", ", key.Select(entry => entry.Value).Distinct().OrderBy(name => name, StringComparer.Ordinal));
                problems.Add("FujuUsageDescription: " + sources + " uses what the system asks the user about, and the application says nowhere why: add <FujuUsageDescription Include=\""
                    + key.Key + "\" Text=\"...\" /> with the sentence the system shows in its question. Without " + key.Key + " the system ends the process when it is asked.");
            }

            return problems;
        }

        /// <summary>The key and string elements of the given texts, leaving out keys the existing plists have.</summary>
        public static string Entries(IEnumerable<KeyValuePair<string, string>> given, string existing)
        {
            var text = new StringBuilder();
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in given)
            {
                if (entry.Value.Trim().Length == 0 || Has(existing, entry.Key) || !written.Add(entry.Key))
                    continue;
                text.Append("\n\t<key>").Append(Escape(entry.Key)).Append("</key>\n\t<string>").Append(Escape(entry.Value)).Append("</string>");
            }

            return text.ToString();
        }

        /// <summary>A whole plist around entries.</summary>
        public static string Plist(string entries) =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n<plist version=\"1.0\">\n<dict>"
            + entries + "\n</dict>\n</plist>\n";

        private static bool Has(string plist, string key) => plist.Contains("<key>" + key + "</key>");

        private static string Escape(string text) => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }

    /// <summary>The merge of declared entitlements into the application's.</summary>
    public static class Entitlements
    {
        /// <summary>The application's entitlements plist (or an empty one) with each key added as true where it is not set.</summary>
        public static string Merge(string? own, IEnumerable<string> declared)
        {
            XDocument document = own is null
                ? XDocument.Parse(UsageDescriptions.Plist(""))
                : XDocument.Parse(own, LoadOptions.PreserveWhitespace);
            XElement dict = document.Root?.Element("dict") ?? throw new System.Xml.XmlException("no top-level <dict>");
            var keys = new HashSet<string>(dict.Elements("key").Select(key => key.Value), StringComparer.Ordinal);
            foreach (string key in declared)
            {
                if (keys.Add(key))
                    dict.Add(new XElement("key", key), new XElement("true"));
            }

            // An empty internal subset would be written as "[]" after the DOCTYPE, which codesign does not read.
            if (document.DocumentType is { } type && string.IsNullOrEmpty(type.InternalSubset))
                type.InternalSubset = null;
            // The system's own reader of entitlements takes <true/> and not <true />, which is how an empty element is written here.
            string body = document.ToString().Replace("<true />", "<true/>").Replace("<false />", "<false/>");
            return (document.Declaration?.ToString() ?? "<?xml version=\"1.0\" encoding=\"UTF-8\"?>") + "\n" + body + "\n";
        }
    }
}
