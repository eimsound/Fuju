// The tasks of Fuju.Linux.Packaging.targets, compiled by MSBuild's RoslynCodeTaskFactory when an application is
// packaged (so nothing has to be installed on the build machine): the icon in the hicolor theme's sizes, the desktop
// entry, the AppStream metainfo and the Flatpak manifest. Only the base class library is used. The test project
// (tests/Fuju.Packaging.Tests) compiles this file with FUJU_PACKAGING_TESTS, which leaves out the MSBuild task classes
// and keeps the writers and the PNG code, so that it can test them and decode the icons the tasks write.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Xml;
#if !FUJU_PACKAGING_TESTS
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
#endif

namespace Fuju.Linux.Packaging
{
#if !FUJU_PACKAGING_TESTS
    /// <summary>
    /// Writes the icon into a hicolor theme directory: an SVG to scalable/apps/&lt;id&gt;.svg, and PNGs of every size
    /// in Sizes (not larger than the raster source) to &lt;n&gt;x&lt;n&gt;/apps/&lt;id&gt;.png, resized from the raster
    /// source (the PNG icon itself, or a PNG rendered from the SVG).
    /// </summary>
    public sealed class FujuLinuxIcons : Task
    {
        /// <summary>The icon as given: a square PNG or an SVG.</summary>
        [Required] public string Icon { get; set; } = "";

        /// <summary>A square PNG to resize from, where Icon is an SVG; none: only the scalable icon.</summary>
        public string RasterSource { get; set; } = "";

        /// <summary>The application id, the icons' file name.</summary>
        [Required] public string Id { get; set; } = "";

        /// <summary>The share/icons/hicolor directory.</summary>
        [Required] public string Hicolor { get; set; } = "";

        /// <summary>The pixel sizes to write.</summary>
        [Required] public string[] Sizes { get; set; } = Array.Empty<string>();

        /// <summary>The files written.</summary>
        [Output] public string[] Written { get; set; } = Array.Empty<string>();

        public override bool Execute()
        {
            var written = new List<string>();
            try
            {
                string raster = RasterSource;
                if (Icon.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
                {
                    string scalable = Path.Combine(Hicolor, "scalable", "apps", Id + ".svg");
                    Directory.CreateDirectory(Path.GetDirectoryName(scalable)!);
                    File.Copy(Icon, scalable, overwrite: true);
                    written.Add(scalable);
                }
                else
                {
                    raster = Icon;
                }

                if (raster.Length != 0)
                {
                    Rgba source = Png.Decode(File.ReadAllBytes(raster));
                    if (source.Width != source.Height)
                    {
                        Log.LogError("FujuIcon: " + raster + " is " + source.Width + " x " + source.Height + "; an icon must be square.");
                        return false;
                    }

                    var skipped = new List<string>();
                    foreach (string text in Sizes)
                    {
                        int size = int.Parse(text, CultureInfo.InvariantCulture);
                        if (size > source.Width)
                        {
                            skipped.Add(text);
                            continue;
                        }

                        string path = Path.Combine(Hicolor, size + "x" + size, "apps", Id + ".png");
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        File.WriteAllBytes(path, Png.Encode(Resampler.Resize(source, size)));
                        written.Add(path);
                    }

                    if (skipped.Count != 0)
                        Log.LogMessage(MessageImportance.High, "FujuIcon: " + raster + " is " + source.Width + " x " + source.Width + ", so the icon has no PNG of " + string.Join(", ", skipped) + " pixels (it is not enlarged); give a 512 x 512 or larger PNG, or an SVG.");
                }
            }
            catch (Exception e) when (e is InvalidDataException or IOException or FormatException)
            {
                Log.LogError("FujuIcon: " + e.Message);
                return false;
            }

            Written = written.ToArray();
            return !Log.HasLoggedErrors;
        }
    }

    /// <summary>Writes share/applications/&lt;id&gt;.desktop and share/metainfo/&lt;id&gt;.metainfo.xml.</summary>
    public sealed class FujuLinuxDesktopFiles : Task
    {
        [Required] public string Share { get; set; } = "";
        [Required] public string Id { get; set; } = "";
        [Required] public string Executable { get; set; } = "";
        [Required] public string Name { get; set; } = "";
        [Required] public string Summary { get; set; } = "";
        public bool SummaryGiven { get; set; }
        public string Description { get; set; } = "";
        [Required] public string Categories { get; set; } = "";
        public string Keywords { get; set; } = "";
        public string License { get; set; } = "";
        [Required] public string MetadataLicense { get; set; } = "";
        public string Developer { get; set; } = "";
        public string DeveloperId { get; set; } = "";
        public string Url { get; set; } = "";
        public string Version { get; set; } = "";
        public string ReleaseDate { get; set; } = "";
        public string DesktopEntryExtra { get; set; } = "";
        public string MetainfoExtra { get; set; } = "";
        /// <summary>The media types of the declared document types (FujuDocumentType), separated by ';'.</summary>
        public string MimeTypes { get; set; } = "";

        [Output] public string DesktopEntry { get; set; } = "";
        [Output] public string Metainfo { get; set; } = "";

        public override bool Execute()
        {
            var app = new LinuxAppInfo
            {
                Id = Id,
                Executable = Executable,
                Name = Name,
                Summary = Summary,
                SummaryGiven = SummaryGiven,
                Description = Description,
                Categories = Categories,
                Keywords = Keywords,
                License = License,
                MetadataLicense = MetadataLicense,
                Developer = Developer,
                DeveloperId = DeveloperId,
                Url = Url,
                Version = Version,
                ReleaseDate = ReleaseDate.Length != 0 ? ReleaseDate : LinuxAppInfo.Today(Environment.GetEnvironmentVariable("SOURCE_DATE_EPOCH")),
                DesktopEntryExtra = DesktopEntryExtra.Length == 0 ? "" : File.ReadAllText(DesktopEntryExtra),
                MetainfoExtra = MetainfoExtra.Length == 0 ? "" : File.ReadAllText(MetainfoExtra),
                MimeTypes = MimeTypes,
            };
            string? problem = app.Problem();
            if (problem is not null)
            {
                Log.LogError("FujuPackage: " + problem);
                return false;
            }

            DesktopEntry = Path.Combine(Share, "applications", Id + ".desktop");
            Metainfo = Path.Combine(Share, "metainfo", Id + ".metainfo.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(DesktopEntry)!);
            Directory.CreateDirectory(Path.GetDirectoryName(Metainfo)!);
            File.WriteAllText(DesktopEntry, app.DesktopEntry(), new UTF8Encoding(false));
            try
            {
                File.WriteAllText(Metainfo, app.Metainfo(), new UTF8Encoding(false));
            }
            catch (XmlException e)
            {
                Log.LogError("FujuPackage: the extra metainfo (FujuMetainfo " + MetainfoExtra + ") is not well-formed XML: " + e.Message);
                return false;
            }

            return true;
        }
    }

    /// <summary>Writes the Flatpak manifest &lt;id&gt;.json that installs the package tree.</summary>
    public sealed class FujuLinuxFlatpakManifest : Task
    {
        [Required] public string Manifest { get; set; } = "";
        [Required] public string Id { get; set; } = "";
        [Required] public string Executable { get; set; } = "";
        [Required] public string Runtime { get; set; } = "";
        [Required] public string RuntimeVersion { get; set; } = "";
        [Required] public string Sdk { get; set; } = "";
        [Required] public string[] FinishArgs { get; set; } = Array.Empty<string>();
        /// <summary>The tarball (an archive source) or the tree (a dir source), relative to the manifest.</summary>
        [Required] public string Source { get; set; } = "";
        public bool SourceIsArchive { get; set; }
        public string Sha256 { get; set; } = "";
        /// <summary>The Flatpak architecture of the executable (aarch64, x86_64).</summary>
        [Required] public string Arch { get; set; } = "";

        public override bool Execute()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Manifest))!);
            File.WriteAllText(Manifest, FlatpakManifest.Write(Id, Executable, Runtime, RuntimeVersion, Sdk, FinishArgs, Source, SourceIsArchive, Sha256.ToLowerInvariant(), Arch), new UTF8Encoding(false));
            return true;
        }
    }
#endif

    /// <summary>What the desktop entry and the metainfo say about the application.</summary>
    public sealed class LinuxAppInfo
    {
        public string Id = "";
        public string Executable = "";
        public string Name = "";
        public string Summary = "";
        /// <summary>Whether Summary was given (it then also becomes the desktop entry's Comment).</summary>
        public bool SummaryGiven;
        /// <summary>Plain text; paragraphs separated by blank lines. Empty: the summary.</summary>
        public string Description = "";
        public string Categories = "";
        public string Keywords = "";
        public string License = "";
        public string MetadataLicense = "";
        public string Developer = "";
        public string DeveloperId = "";
        public string Url = "";
        public string Version = "";
        public string ReleaseDate = "";
        /// <summary>Lines added to the [Desktop Entry] group.</summary>
        public string DesktopEntryExtra = "";
        /// <summary>XML elements added to the component.</summary>
        public string MetainfoExtra = "";
        /// <summary>
        /// The media types the application opens, separated by ';': the desktop entry's MimeType, and %F in its Exec so
        /// that the files reach the command line. Empty: the application opens none.
        /// </summary>
        public string MimeTypes = "";

        /// <summary>The release date by default: that of SOURCE_DATE_EPOCH (reproducible builds) where it is set, else today, in UTC.</summary>
        public static string Today(string? sourceDateEpoch)
        {
            DateTime date = long.TryParse(sourceDateEpoch, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
                ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds)
                : DateTime.UtcNow;
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>Why the files cannot be written, or null.</summary>
        public string? Problem()
        {
            foreach (char c in Executable)
            {
                // The desktop entry specification's reserved characters inside a quoted Exec argument, and control characters.
                if (c is '"' or '$' or '%' or '\\' or '`' || char.IsControl(c))
                    return "the executable's name '" + Executable + "' has a character a desktop entry's Exec cannot hold.";
            }

            return null;
        }

        /// <summary>The desktop entry (freedesktop Desktop Entry Specification 1.5).</summary>
        public string DesktopEntry()
        {
            string extra = DesktopEntryExtra.Replace("\r\n", "\n").Trim('\n', ' ');
            var text = new StringBuilder();
            text.Append("[Desktop Entry]\n");
            text.Append("Type=Application\n");
            text.Append("Version=1.5\n");
            text.Append("Name=").Append(EntryString(Name)).Append('\n');
            if (SummaryGiven && !HasKey(extra, "Comment"))
                text.Append("Comment=").Append(EntryString(Summary)).Append('\n');
            string mimeTypes = MimeTypeList();
            text.Append("Exec=").Append(Executable.IndexOf(' ') >= 0 || Executable.IndexOf('\'') >= 0 ? "\"" + Executable + "\"" : Executable)
                .Append(mimeTypes.Length != 0 ? " %F" : "").Append('\n');
            text.Append("Icon=").Append(Id).Append('\n');
            text.Append("Terminal=false\n");
            text.Append("Categories=").Append(List(Categories)).Append('\n');
            if (Keywords.Length != 0 && !HasKey(extra, "Keywords"))
                text.Append("Keywords=").Append(List(Keywords)).Append('\n');
            text.Append("StartupWMClass=").Append(Id).Append('\n');
            if (mimeTypes.Length != 0 && !HasKey(extra, "MimeType"))
                text.Append("MimeType=").Append(mimeTypes).Append('\n');
            if (extra.Length != 0)
                text.Append(extra).Append('\n');
            return text.ToString();
        }

        /// <summary>The AppStream metainfo of a desktop application (AppStream 1.0).</summary>
        public string Metainfo()
        {
            var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = new UTF8Encoding(false), NewLineChars = "\n" };
            using var stream = new MemoryStream();
            using (XmlWriter xml = XmlWriter.Create(stream, settings))
            {
                xml.WriteStartDocument();
                xml.WriteStartElement("component");
                xml.WriteAttributeString("type", "desktop-application");
                xml.WriteElementString("id", Id);
                xml.WriteElementString("metadata_license", MetadataLicense);
                if (License.Length != 0)
                    xml.WriteElementString("project_license", License);
                xml.WriteElementString("name", Name);
                xml.WriteElementString("summary", Summary);
                xml.WriteStartElement("description");
                foreach (string paragraph in Paragraphs(Description.Length != 0 ? Description : Summary))
                    xml.WriteElementString("p", paragraph);
                xml.WriteEndElement();
                if (Developer.Length != 0)
                {
                    xml.WriteStartElement("developer");
                    if (DeveloperId.Length != 0)
                        xml.WriteAttributeString("id", DeveloperId);
                    xml.WriteElementString("name", Developer);
                    xml.WriteEndElement();
                }

                if (Url.Length != 0)
                {
                    xml.WriteStartElement("url");
                    xml.WriteAttributeString("type", "homepage");
                    xml.WriteString(Url);
                    xml.WriteEndElement();
                }

                xml.WriteStartElement("launchable");
                xml.WriteAttributeString("type", "desktop-id");
                xml.WriteString(Id + ".desktop");
                xml.WriteEndElement();
                xml.WriteStartElement("provides");
                xml.WriteElementString("binary", Executable);
                xml.WriteEndElement();
                // Fuju's windows take a pointer and a keyboard. Touch is delivered too, but whether an application
                // can be used by touch alone is its own claim to make (FujuMetainfo).
                xml.WriteStartElement("supports");
                foreach (string control in new[] { "pointing", "keyboard" })
                    xml.WriteElementString("control", control);
                xml.WriteEndElement();
                xml.WriteStartElement("content_rating");
                xml.WriteAttributeString("type", "oars-1.1");
                xml.WriteEndElement();
                if (Version.Length != 0)
                {
                    xml.WriteStartElement("releases");
                    xml.WriteStartElement("release");
                    xml.WriteAttributeString("version", Version);
                    xml.WriteAttributeString("date", ReleaseDate);
                    xml.WriteEndElement();
                    xml.WriteEndElement();
                }

                if (MetainfoExtra.Trim().Length != 0)
                {
                    using var reader = XmlReader.Create(new StringReader(MetainfoExtra), new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment, IgnoreWhitespace = true, IgnoreComments = true });
                    reader.MoveToContent();
                    while (!reader.EOF)
                    {
                        if (reader.NodeType == XmlNodeType.Element)
                            xml.WriteNode(reader, true);
                        else
                            reader.Read();
                    }
                }

                xml.WriteEndElement();
                xml.WriteEndDocument();
            }

            return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
        }

        private static IEnumerable<string> Paragraphs(string text)
        {
            foreach (string block in text.Replace("\r\n", "\n").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string paragraph = string.Join(" ", block.Split(new[] { '\n', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
                if (paragraph.Length != 0)
                    yield return paragraph;
            }
        }

        private static string EntryString(string value) =>
            value.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");

        /// <summary>MimeTypes as a desktop entry list: each type once, in order, ending with ';'.</summary>
        private string MimeTypeList()
        {
            var types = new List<string>();
            foreach (string part in MimeTypes.Split(';'))
            {
                string type = part.Trim();
                if (type.Length != 0 && !types.Contains(type))
                    types.Add(type);
            }

            return types.Count == 0 ? "" : string.Join(";", types) + ";";
        }

        private static string List(string value)
        {
            string list = value.Trim();
            return list.Length == 0 || list.EndsWith(";", StringComparison.Ordinal) ? list : list + ";";
        }

        private static bool HasKey(string lines, string key)
        {
            foreach (string line in lines.Split('\n'))
            {
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith(key, StringComparison.Ordinal) && trimmed.Substring(key.Length).TrimStart().StartsWith("=", StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
    }

    /// <summary>The Flatpak manifest (flatpak-manifest(5)) in JSON, which flatpak-builder reads as it reads YAML.</summary>
    public static class FlatpakManifest
    {
        public static string Write(string id, string executable, string runtime, string runtimeVersion, string sdk, string[] finishArgs, string source, bool sourceIsArchive, string sha256, string arch)
        {
            string quoted = "'" + executable.Replace("'", "'\\''") + "'";
            var json = new StringBuilder();
            json.Append("{\n");
            Member(json, 1, "id", id).Append(",\n");
            Member(json, 1, "runtime", runtime).Append(",\n");
            Member(json, 1, "runtime-version", runtimeVersion).Append(",\n");
            Member(json, 1, "sdk", sdk).Append(",\n");
            Member(json, 1, "command", executable).Append(",\n");
            Indent(json, 1).Append("\"finish-args\": ");
            Array(json, 1, finishArgs).Append(",\n");
            Indent(json, 1).Append("\"modules\": [\n");
            Indent(json, 2).Append("{\n");
            Member(json, 3, "name", executable).Append(",\n");
            Member(json, 3, "buildsystem", "simple").Append(",\n");
            // The executable is published by Native AOT, already stripped, with its symbols beside it if at all; it
            // is installed as it is.
            Indent(json, 3).Append("\"build-options\": {\n");
            Indent(json, 4).Append("\"no-debuginfo\": true,\n");
            Indent(json, 4).Append("\"strip\": false\n");
            Indent(json, 3).Append("},\n");
            Indent(json, 3).Append("\"build-commands\": ");
            Array(json, 3, new[]
            {
                "install -Dm755 bin/" + quoted + " /app/bin/" + quoted,
                "mkdir -p /app/share",
                "cp -R share/. /app/share/",
            }).Append(",\n");
            Indent(json, 3).Append("\"sources\": [\n");
            Indent(json, 4).Append("{\n");
            Member(json, 5, "type", sourceIsArchive ? "archive" : "dir").Append(",\n");
            Member(json, 5, "path", source).Append(",\n");
            if (sourceIsArchive)
            {
                // The tarball holds bin/ and share/ at its root, not one directory.
                Indent(json, 5).Append("\"strip-components\": 0,\n");
                if (sha256.Length != 0)
                    Member(json, 5, "sha256", sha256).Append(",\n");
            }

            Indent(json, 5).Append("\"only-arches\": ");
            Array(json, 5, new[] { arch }).Append('\n');
            Indent(json, 4).Append("}\n");
            Indent(json, 3).Append("]\n");
            Indent(json, 2).Append("}\n");
            Indent(json, 1).Append("]\n");
            json.Append("}\n");
            return json.ToString();
        }

        private static StringBuilder Indent(StringBuilder json, int depth) => json.Append(' ', depth * 2);

        private static StringBuilder Member(StringBuilder json, int depth, string name, string value) =>
            String(String(Indent(json, depth), name).Append(": "), value);

        private static StringBuilder Array(StringBuilder json, int depth, string[] values)
        {
            if (values.Length == 0)
                return json.Append("[]");
            json.Append("[\n");
            for (int i = 0; i < values.Length; i++)
            {
                String(Indent(json, depth + 1), values[i]);
                json.Append(i + 1 < values.Length ? ",\n" : "\n");
            }

            return Indent(json, depth).Append(']');
        }

        private static StringBuilder String(StringBuilder json, string value)
        {
            json.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (c < ' ')
                            json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            json.Append(c);
                        break;
                }
            }

            return json.Append('"');
        }
    }

    /// <summary>An image of 8-bit RGBA pixels, not premultiplied, rows top to bottom.</summary>
    public sealed class Rgba
    {
        public Rgba(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new byte[checked(width * height * 4)];
        }

        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }
    }

    /// <summary>Area-weighted (box filter) resizing in premultiplied alpha: every source pixel contributes by how much of it the target pixel covers.</summary>
    public static class Resampler
    {
        public static Rgba Resize(Rgba source, int size)
        {
            if (source.Width == size && source.Height == size)
            {
                var copy = new Rgba(size, size);
                Buffer.BlockCopy(source.Pixels, 0, copy.Pixels, 0, copy.Pixels.Length);
                return copy;
            }

            (int[] firstX, float[][] weightsX) = Weights(source.Width, size);
            (int[] firstY, float[][] weightsY) = Weights(source.Height, size);

            // Horizontal pass into premultiplied floats, then vertical.
            int w = source.Width;
            var rows = new float[source.Height * size * 4];
            byte[] src = source.Pixels;
            for (int y = 0; y < source.Height; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    float[] weights = weightsX[x];
                    for (int k = 0; k < weights.Length; k++)
                    {
                        int i = (y * w + firstX[x] + k) * 4;
                        float alpha = src[i + 3] * weights[k];
                        r += src[i] * alpha;
                        g += src[i + 1] * alpha;
                        b += src[i + 2] * alpha;
                        a += alpha;
                    }

                    int o = (y * size + x) * 4;
                    rows[o] = r;
                    rows[o + 1] = g;
                    rows[o + 2] = b;
                    rows[o + 3] = a;
                }
            }

            var result = new Rgba(size, size);
            byte[] dst = result.Pixels;
            for (int y = 0; y < size; y++)
            {
                float[] weights = weightsY[y];
                for (int x = 0; x < size; x++)
                {
                    float r = 0, g = 0, b = 0, a = 0;
                    for (int k = 0; k < weights.Length; k++)
                    {
                        int i = ((firstY[y] + k) * size + x) * 4;
                        float weight = weights[k];
                        r += rows[i] * weight;
                        g += rows[i + 1] * weight;
                        b += rows[i + 2] * weight;
                        a += rows[i + 3] * weight;
                    }

                    int o = (y * size + x) * 4;
                    if (a <= 0)
                    {
                        dst[o] = dst[o + 1] = dst[o + 2] = dst[o + 3] = 0;
                        continue;
                    }

                    dst[o] = ToByte(r / a);
                    dst[o + 1] = ToByte(g / a);
                    dst[o + 2] = ToByte(b / a);
                    dst[o + 3] = ToByte(a);
                }
            }

            return result;
        }

        private static byte ToByte(float value) => value <= 0 ? (byte)0 : value >= 255 ? (byte)255 : (byte)(value + 0.5f);

        // For each target pixel, the first source pixel it covers and the share of the target pixel each covered
        // source pixel has (summing to 1). Enlarging falls back to linear interpolation between pixel centres.
        private static (int[] First, float[][] Weights) Weights(int from, int to)
        {
            var first = new int[to];
            var weights = new float[to][];
            double scale = (double)from / to;
            for (int i = 0; i < to; i++)
            {
                if (scale >= 1)
                {
                    double start = i * scale, end = (i + 1) * scale;
                    int s = (int)Math.Floor(start), e = Math.Min(from, (int)Math.Ceiling(end));
                    first[i] = s;
                    weights[i] = new float[e - s];
                    for (int k = s; k < e; k++)
                        weights[i][k - s] = (float)((Math.Min(end, k + 1) - Math.Max(start, k)) / scale);
                }
                else
                {
                    double centre = Math.Max(0, Math.Min(from - 1, (i + 0.5) * scale - 0.5));
                    int s = Math.Min(from - 2, (int)Math.Floor(centre));
                    if (from == 1)
                    {
                        first[i] = 0;
                        weights[i] = new[] { 1f };
                        continue;
                    }

                    float t = (float)(centre - s);
                    first[i] = s;
                    weights[i] = new[] { 1 - t, t };
                }
            }

            return (first, weights);
        }
    }

    /// <summary>A PNG decoder (every colour type and bit depth, palettes, tRNS, Adam7) and an RGBA encoder.</summary>
    public static class Png
    {
        private static readonly byte[] Signature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        public static Rgba Decode(byte[] file)
        {
            for (int i = 0; i < Signature.Length; i++)
            {
                if (file.Length < Signature.Length || file[i] != Signature[i])
                    throw new InvalidDataException("not a PNG file.");
            }

            int width = 0, height = 0, depth = 0, colour = 0, interlace = 0;
            byte[]? palette = null, transparency = null;
            using var idat = new MemoryStream();
            int position = 8;
            while (true)
            {
                if (position + 12 > file.Length)
                    throw new InvalidDataException("the PNG file ends early.");
                int length = BigEndian(file, position);
                string type = Encoding.ASCII.GetString(file, position + 4, 4);
                int data = position + 8;
                if (length < 0 || data + length + 4 > file.Length)
                    throw new InvalidDataException("the PNG file ends early.");
                if (type == "IHDR")
                {
                    width = BigEndian(file, data);
                    height = BigEndian(file, data + 4);
                    depth = file[data + 8];
                    colour = file[data + 9];
                    interlace = file[data + 12];
                }
                else if (type == "PLTE")
                {
                    palette = Slice(file, data, length);
                }
                else if (type == "tRNS")
                {
                    transparency = Slice(file, data, length);
                }
                else if (type == "IDAT")
                {
                    idat.Write(file, data, length);
                }
                else if (type == "IEND")
                {
                    break;
                }

                position = data + length + 4;
            }

            int channels = colour switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new InvalidDataException("the PNG file has an unknown colour type " + colour + ".") };
            if (width <= 0 || height <= 0 || width > 16384 || height > 16384)
                throw new InvalidDataException("the PNG file's size " + width + " x " + height + " is not supported.");
            if (colour == 3 && palette is null)
                throw new InvalidDataException("the PNG file has no palette.");

            // A zlib stream: a two-byte header, deflate data, an Adler-32 (DeflateStream, as netstandard has no ZLibStream).
            byte[] raw;
            if (idat.Length < 2 || (idat.GetBuffer()[0] & 0x0F) != 8 || (idat.GetBuffer()[1] & 0x20) != 0)
                throw new InvalidDataException("the PNG file's image data is not a zlib stream.");
            idat.Position = 2;
            using (var inflater = new DeflateStream(idat, CompressionMode.Decompress))
            using (var output = new MemoryStream())
            {
                inflater.CopyTo(output);
                raw = output.ToArray();
            }

            var image = new Rgba(width, height);
            int bitsPerPixel = channels * depth;
            int bytesPerPixel = Math.Max(1, bitsPerPixel / 8);
            int offset = 0;
            if (interlace == 0)
            {
                Unfilter(raw, ref offset, width, height, bitsPerPixel, bytesPerPixel, (x, y) => (x, y), image, colour, depth, palette, transparency);
            }
            else
            {
                int[] startX = { 0, 4, 0, 2, 0, 1, 0 }, startY = { 0, 0, 4, 0, 2, 0, 1 };
                int[] stepX = { 8, 8, 4, 4, 2, 2, 1 }, stepY = { 8, 8, 8, 4, 4, 2, 2 };
                for (int pass = 0; pass < 7; pass++)
                {
                    int passWidth = (width - startX[pass] + stepX[pass] - 1) / stepX[pass];
                    int passHeight = (height - startY[pass] + stepY[pass] - 1) / stepY[pass];
                    if (passWidth <= 0 || passHeight <= 0)
                        continue;
                    int p = pass;
                    Unfilter(raw, ref offset, passWidth, passHeight, bitsPerPixel, bytesPerPixel, (x, y) => (startX[p] + x * stepX[p], startY[p] + y * stepY[p]), image, colour, depth, palette, transparency);
                }
            }

            return image;
        }

        private static void Unfilter(byte[] raw, ref int offset, int width, int height, int bitsPerPixel, int bytesPerPixel, Func<int, int, (int X, int Y)> place, Rgba image, int colour, int depth, byte[]? palette, byte[]? transparency)
        {
            int stride = (width * bitsPerPixel + 7) / 8;
            var previous = new byte[stride];
            var line = new byte[stride];
            for (int y = 0; y < height; y++)
            {
                if (offset + 1 + stride > raw.Length)
                    throw new InvalidDataException("the PNG file's image data ends early.");
                int filter = raw[offset];
                Buffer.BlockCopy(raw, offset + 1, line, 0, stride);
                offset += 1 + stride;
                for (int i = 0; i < stride; i++)
                {
                    int left = i >= bytesPerPixel ? line[i - bytesPerPixel] : 0;
                    int up = previous[i];
                    int corner = i >= bytesPerPixel ? previous[i - bytesPerPixel] : 0;
                    line[i] = filter switch
                    {
                        0 => line[i],
                        1 => (byte)(line[i] + left),
                        2 => (byte)(line[i] + up),
                        3 => (byte)(line[i] + ((left + up) >> 1)),
                        4 => (byte)(line[i] + Paeth(left, up, corner)),
                        _ => throw new InvalidDataException("the PNG file has an unknown filter " + filter + "."),
                    };
                }

                for (int x = 0; x < width; x++)
                {
                    (int px, int py) = place(x, y);
                    int o = (py * image.Width + px) * 4;
                    Pixel(line, x, colour, depth, palette, transparency, image.Pixels, o);
                }

                (previous, line) = (line, previous);
            }
        }

        private static void Pixel(byte[] line, int x, int colour, int depth, byte[]? palette, byte[]? transparency, byte[] pixels, int o)
        {
            int Sample(int index)
            {
                if (depth == 8)
                    return line[index];
                if (depth == 16)
                    return line[index * 2];
                int bit = index * depth;
                return (line[bit >> 3] >> (8 - depth - (bit & 7))) & ((1 << depth) - 1);
            }

            int Raw(int index) => depth == 16 ? (line[index * 2] << 8) | line[index * 2 + 1] : Sample(index);
            int Scale(int value) => depth >= 8 ? value : value * 255 / ((1 << depth) - 1);
            bool IsKey(int index, int value) => transparency is not null && transparency.Length >= index * 2 + 2 && ((transparency[index * 2] << 8) | transparency[index * 2 + 1]) == value;
            switch (colour)
            {
                case 0:
                {
                    byte grey = (byte)Scale(Sample(x));
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = grey;
                    pixels[o + 3] = IsKey(0, Raw(x)) ? (byte)0 : (byte)255;
                    break;
                }
                case 2:
                    pixels[o] = (byte)Sample(x * 3);
                    pixels[o + 1] = (byte)Sample(x * 3 + 1);
                    pixels[o + 2] = (byte)Sample(x * 3 + 2);
                    pixels[o + 3] = IsKey(0, Raw(x * 3)) && IsKey(1, Raw(x * 3 + 1)) && IsKey(2, Raw(x * 3 + 2)) ? (byte)0 : (byte)255;
                    break;
                case 3:
                {
                    int index = Sample(x);
                    if (index * 3 + 2 >= palette!.Length)
                        throw new InvalidDataException("the PNG file has a colour outside its palette.");
                    pixels[o] = palette[index * 3];
                    pixels[o + 1] = palette[index * 3 + 1];
                    pixels[o + 2] = palette[index * 3 + 2];
                    pixels[o + 3] = transparency is not null && index < transparency.Length ? transparency[index] : (byte)255;
                    break;
                }
                case 4:
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = (byte)Sample(x * 2);
                    pixels[o + 3] = (byte)Sample(x * 2 + 1);
                    break;
                default:
                    pixels[o] = (byte)Sample(x * 4);
                    pixels[o + 1] = (byte)Sample(x * 4 + 1);
                    pixels[o + 2] = (byte)Sample(x * 4 + 2);
                    pixels[o + 3] = (byte)Sample(x * 4 + 3);
                    break;
            }
        }

        /// <summary>An 8-bit RGBA PNG, each row filtered with the filter that gives the smallest sum of absolute differences.</summary>
        public static byte[] Encode(Rgba image)
        {
            int stride = image.Width * 4;
            var filtered = new byte[(stride + 1) * image.Height];
            var candidate = new byte[stride];
            var best = new byte[stride];
            for (int y = 0; y < image.Height; y++)
            {
                int row = y * stride;
                long bestScore = long.MaxValue;
                int bestFilter = 0;
                for (int filter = 0; filter < 5; filter++)
                {
                    long score = 0;
                    for (int i = 0; i < stride; i++)
                    {
                        int value = image.Pixels[row + i];
                        int left = i >= 4 ? image.Pixels[row + i - 4] : 0;
                        int up = y > 0 ? image.Pixels[row - stride + i] : 0;
                        int corner = i >= 4 && y > 0 ? image.Pixels[row - stride + i - 4] : 0;
                        byte b = filter switch
                        {
                            0 => (byte)value,
                            1 => (byte)(value - left),
                            2 => (byte)(value - up),
                            3 => (byte)(value - ((left + up) >> 1)),
                            _ => (byte)(value - Paeth(left, up, corner)),
                        };
                        candidate[i] = b;
                        score += b < 128 ? b : 256 - b;
                    }

                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestFilter = filter;
                        Buffer.BlockCopy(candidate, 0, best, 0, stride);
                    }
                }

                filtered[y * (stride + 1)] = (byte)bestFilter;
                Buffer.BlockCopy(best, 0, filtered, y * (stride + 1) + 1, stride);
            }

            using var compressed = new MemoryStream();
            compressed.WriteByte(0x78); // deflate, 32 KB window
            compressed.WriteByte(0xDA); // best compression; the header is a multiple of 31
            using (var deflater = new DeflateStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
                deflater.Write(filtered, 0, filtered.Length);
            uint adler = Adler32(filtered);
            var trailer = new byte[4];
            WriteBigEndian(trailer, 0, (int)adler);
            compressed.Write(trailer, 0, 4);

            using var file = new MemoryStream();
            file.Write(Signature, 0, Signature.Length);
            var header = new byte[13];
            WriteBigEndian(header, 0, image.Width);
            WriteBigEndian(header, 4, image.Height);
            header[8] = 8; // bit depth
            header[9] = 6; // RGBA
            Chunk(file, "IHDR", header);
            Chunk(file, "IDAT", compressed.ToArray());
            Chunk(file, "IEND", Array.Empty<byte>());
            return file.ToArray();
        }

        private static uint Adler32(byte[] data)
        {
            uint a = 1, b = 0;
            int i = 0;
            while (i < data.Length)
            {
                int end = Math.Min(data.Length, i + 5552);
                for (; i < end; i++)
                {
                    a += data[i];
                    b += a;
                }

                a %= 65521;
                b %= 65521;
            }

            return (b << 16) | a;
        }

        private static int Paeth(int a, int b, int c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        private static void Chunk(Stream file, string type, byte[] data)
        {
            var length = new byte[4];
            WriteBigEndian(length, 0, data.Length);
            file.Write(length, 0, 4);
            byte[] name = Encoding.ASCII.GetBytes(type);
            file.Write(name, 0, 4);
            file.Write(data, 0, data.Length);
            uint crc = Crc(Crc(0xFFFFFFFFu, name), data) ^ 0xFFFFFFFFu;
            var check = new byte[4];
            WriteBigEndian(check, 0, (int)crc);
            file.Write(check, 0, 4);
        }

        private static uint[]? s_crcTable;

        private static uint Crc(uint crc, byte[] data)
        {
            uint[] table = s_crcTable ??= CrcTable();
            foreach (byte b in data)
                crc = table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }

        private static uint[] CrcTable()
        {
            var table = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++)
                    c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                table[n] = c;
            }

            return table;
        }

        private static int BigEndian(byte[] data, int offset) => (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];

        private static void WriteBigEndian(byte[] data, int offset, int value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        private static byte[] Slice(byte[] data, int offset, int length)
        {
            var slice = new byte[length];
            Buffer.BlockCopy(data, offset, slice, 0, length);
            return slice;
        }
    }
}
