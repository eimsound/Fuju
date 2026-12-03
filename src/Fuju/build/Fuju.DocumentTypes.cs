// The task that turns an application's FujuDocumentType items into Apple's declarations (CFBundleDocumentTypes, and on
// iOS UTImportedTypeDeclarations), compiled by MSBuild's RoslynCodeTaskFactory when an application that declares document
// types is packaged for macOS or built for iOS (Fuju.targets declares it). Only the base class library is used. The test
// project (tests/Fuju.Packaging.Tests) compiles this file with FUJU_PACKAGING_TESTS, which leaves out the MSBuild task
// class and keeps the writer.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
#if !FUJU_PACKAGING_TESTS
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
#endif

namespace Fuju.Build
{
#if !FUJU_PACKAGING_TESTS
    /// <summary>
    /// Writes the Info.plist entries that declare the application's document types: into the Entries output (key and
    /// value elements of the top-level dictionary, for the macOS bundle's Info.plist) and, where File is set, as a whole
    /// plist (iOS's partial app manifest).
    /// </summary>
    public sealed class FujuAppleDocumentTypes : Task
    {
        /// <summary>The FujuDocumentType items: the name, and Extensions, MediaTypes, ContentTypes, Role metadata.</summary>
        [Required] public ITaskItem[] DocumentTypes { get; set; } = Array.Empty<ITaskItem>();

        /// <summary>macos or ios.</summary>
        [Required] public string System { get; set; } = "";

        /// <summary>CFBundleIdentifier, the prefix of the types iOS declares for extensions without a content type.</summary>
        public string BundleIdentifier { get; set; } = "";

        /// <summary>Where to write a whole plist of the entries; none: only Entries.</summary>
        public string File { get; set; } = "";

        [Output] public string Entries { get; set; } = "";

        public override bool Execute()
        {
            var kinds = new List<DocumentType>();
            foreach (ITaskItem item in DocumentTypes)
            {
                kinds.Add(new DocumentType(item.ItemSpec, item.GetMetadata("Extensions"), item.GetMetadata("MediaTypes"),
                    item.GetMetadata("ContentTypes"), item.GetMetadata("Role")));
            }

            bool ios = System == "ios";
            foreach (DocumentType kind in kinds)
            {
                string? problem = kind.Problem(ios);
                if (problem is not null)
                {
                    Log.LogError("FujuDocumentType: " + problem);
                    return false;
                }
            }

            Entries = AppleDocumentTypes.Entries(kinds, ios, BundleIdentifier);
            if (File.Length != 0)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(File))!);
                global::System.IO.File.WriteAllText(File, AppleDocumentTypes.Plist(Entries), new UTF8Encoding(false));
            }

            return true;
        }
    }
#endif

    /// <summary>One FujuDocumentType item.</summary>
    public sealed class DocumentType
    {
        public DocumentType(string name, string extensions, string mediaTypes, string contentTypes, string role)
        {
            Name = name.Trim();
            Extensions = Split(extensions, trimDot: true);
            MediaTypes = Split(mediaTypes, trimDot: false);
            ContentTypes = Split(contentTypes, trimDot: false);
            Role = role.Trim().Length == 0 ? "Editor" : role.Trim();
        }

        /// <summary>The name the system shows for the kind.</summary>
        public string Name { get; }

        /// <summary>File name extensions, without the dot.</summary>
        public List<string> Extensions { get; }

        /// <summary>MIME types (text/markdown).</summary>
        public List<string> MediaTypes { get; }

        /// <summary>Apple's uniform type identifiers (net.daringfireball.markdown).</summary>
        public List<string> ContentTypes { get; }

        /// <summary>Editor (the application opens and saves the kind) or Viewer (it only opens it).</summary>
        public string Role { get; }

        /// <summary>What is wrong with the declaration, or null.</summary>
        public string? Problem(bool ios)
        {
            if (Name.Length == 0)
                return "a document type needs a name (Include).";
            if (Role != "Editor" && Role != "Viewer")
                return "the Role of " + Name + " is " + Role + "; it is Editor or Viewer.";
            if (Extensions.Count == 0 && MediaTypes.Count == 0 && ContentTypes.Count == 0)
                return Name + " names no Extensions, MediaTypes or ContentTypes.";
            if (ios && ContentTypes.Count == 0 && Extensions.Count == 0)
                return Name + " needs ContentTypes or Extensions on iOS, which matches files by their type.";
            return null;
        }

        private static List<string> Split(string text, bool trimDot)
        {
            var values = new List<string>();
            foreach (string part in text.Split(';'))
            {
                string value = part.Trim();
                if (trimDot)
                    value = value.TrimStart('.');
                if (value.Length != 0 && !values.Contains(value))
                    values.Add(value);
            }

            return values;
        }
    }

    /// <summary>Apple's declarations of the document types an application opens.</summary>
    public static class AppleDocumentTypes
    {
        /// <summary>
        /// The Info.plist entries, as key and value elements of the top-level dictionary. CFBundleDocumentTypes lists each
        /// kind with its name and role and, where content types are given, LSItemContentTypes; on macOS a kind without
        /// them is matched by its extensions and MIME types instead. iOS matches only content types: a kind given only by
        /// extensions gets a type of the application's own, &lt;bundle id&gt;.&lt;name&gt;, declared in
        /// UTImportedTypeDeclarations (the system's own declaration wins for an extension it knows, so a kind such as
        /// txt names public.plain-text in ContentTypes instead), and the documents are opened in place
        /// (LSSupportsOpeningDocumentsInPlace).
        /// </summary>
        public static string Entries(List<DocumentType> kinds, bool ios, string bundleIdentifier)
        {
            var text = new StringBuilder();
            var imported = new StringBuilder();
            text.Append("\t<key>CFBundleDocumentTypes</key>\n\t<array>\n");
            foreach (DocumentType kind in kinds)
            {
                text.Append("\t\t<dict>\n");
                Key(text, 3, "CFBundleTypeName").Append("\t\t\t<string>").Append(Escape(kind.Name)).Append("</string>\n");
                Key(text, 3, "CFBundleTypeRole").Append("\t\t\t<string>").Append(kind.Role).Append("</string>\n");
                List<string> contentTypes = kind.ContentTypes;
                if (ios && contentTypes.Count == 0)
                {
                    string identifier = ImportedIdentifier(bundleIdentifier, kind.Name);
                    contentTypes = new List<string> { identifier };
                    imported.Append("\t\t<dict>\n");
                    Key(imported, 3, "UTTypeIdentifier").Append("\t\t\t<string>").Append(Escape(identifier)).Append("</string>\n");
                    Key(imported, 3, "UTTypeDescription").Append("\t\t\t<string>").Append(Escape(kind.Name)).Append("</string>\n");
                    Key(imported, 3, "UTTypeConformsTo");
                    Array(imported, 3, new List<string> { "public.data", "public.content" });
                    Key(imported, 3, "UTTypeTagSpecification").Append("\t\t\t<dict>\n");
                    Key(imported, 4, "public.filename-extension");
                    Array(imported, 4, kind.Extensions);
                    if (kind.MediaTypes.Count != 0)
                    {
                        Key(imported, 4, "public.mime-type");
                        Array(imported, 4, kind.MediaTypes);
                    }

                    imported.Append("\t\t\t</dict>\n\t\t</dict>\n");
                }

                if (contentTypes.Count != 0)
                {
                    Key(text, 3, "LSItemContentTypes");
                    Array(text, 3, contentTypes);
                }
                else
                {
                    if (kind.Extensions.Count != 0)
                    {
                        Key(text, 3, "CFBundleTypeExtensions");
                        Array(text, 3, kind.Extensions);
                    }

                    if (kind.MediaTypes.Count != 0)
                    {
                        Key(text, 3, "CFBundleTypeMIMETypes");
                        Array(text, 3, kind.MediaTypes);
                    }
                }

                text.Append("\t\t</dict>\n");
            }

            text.Append("\t</array>\n");
            if (imported.Length != 0)
                text.Append("\t<key>UTImportedTypeDeclarations</key>\n\t<array>\n").Append(imported).Append("\t</array>\n");
            if (ios)
                text.Append("\t<key>LSSupportsOpeningDocumentsInPlace</key>\n\t<true/>\n");
            return text.ToString();
        }

        /// <summary>A whole plist of the entries.</summary>
        public static string Plist(string entries) =>
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
            + "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n"
            + "<plist version=\"1.0\">\n<dict>\n" + entries + "</dict>\n</plist>\n";

        /// <summary>The application's own type for a kind: the bundle identifier and the name's letters and digits.</summary>
        public static string ImportedIdentifier(string bundleIdentifier, string name)
        {
            var text = new StringBuilder(bundleIdentifier.Length == 0 ? "com.example.app" : bundleIdentifier).Append('.');
            foreach (char c in name)
            {
                if (c < 128 && (char.IsLetterOrDigit(c) || c == '-'))
                    text.Append(char.ToLowerInvariant(c));
            }

            return text.ToString();
        }

        private static StringBuilder Key(StringBuilder text, int depth, string key) =>
            text.Append('\t', depth).Append("<key>").Append(Escape(key)).Append("</key>\n");

        private static void Array(StringBuilder text, int depth, List<string> values)
        {
            text.Append('\t', depth).Append("<array>\n");
            foreach (string value in values)
                text.Append('\t', depth + 1).Append("<string>").Append(Escape(value)).Append("</string>\n");
            text.Append('\t', depth).Append("</array>\n");
        }

        private static string Escape(string value) => value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
    }
}
