// Generates THIRD-PARTY-NOTICES at the repository root: the notices of everything Fuju contains or is built with
// that is not Fuju's own (Fuju itself is under the Apache License 2.0: LICENSE and NOTICE).
//
//   dotnet run --file tools/licenses/ThirdPartyNotices.cs             (from the repository root) write the file
//   dotnet run --file tools/licenses/ThirdPartyNotices.cs -- --check  fail if the committed file differs
//   dotnet run --file tools/licenses/ThirdPartyNotices.cs -- --self-test   check the licence-expression rules
//
// Inputs:
//   native/Cargo.lock              every Rust crate of the native library (all platform sets together, build-time
//                                  crates included). A crates.io crate's licence and licence files are read from
//                                  Cargo's registry sources: run `cargo fetch --locked` in native/ first (build.sh
//                                  does). Crates without a registry source (fetched into native/third_party) must be
//                                  claimed by a component file's Crates: line.
//   tools/licenses/components/*.txt  the hand-maintained list: one file per component that is not a crates.io crate.
//                                  Header lines, a blank line, then free text printed with the component:
//                                    Name:     what it is (required)
//                                    Version:  the pinned version or commit
//                                    License:  an SPDX expression (required)
//                                    Source:   where it comes from
//                                    Section:  native | core | linux | icons | repository (required; see Sections
//                                              below)
//                                    Packages: the packages that contain it ("Fuju, Fuju.Icons.Fluent"); by default
//                                              the section's (native: Fuju.Native, core: Fuju, linux: Fuju.Linux;
//                                              icons and repository: none)
//                                    Crates:   Cargo.lock packages it covers ("name version, name version")
//                                    Notice:   a file of the repository whose text is reproduced (repeatable);
//                                              "path#copyright" reproduces the <copyright> element of an XML file
//                                  Icon sets and fonts go in the "icons" section: Microsoft's Fluent System Icons get
//                                  their own file there (components/fluent-system-icons.txt) when they are vendored.
//   tools/licenses/texts/          licence texts, fetched from their publishers, for components that ship none.
//
// Every licence must be on the allow-list below: an expression passes when one alternative of each OR is allowed
// and every part of each AND is. A copyleft or unknown licence therefore stops the generator, which is the point;
// widen the list only after the owner has agreed to the licence.
//
// Each package's licence expression (PackageLicenseExpression, read by src/Fuju.Pack.targets from the "Package licence
// of" lines this writes) is Apache-2.0, Fuju's own, AND every licence its components and, for Fuju.Native, the crates
// are used under. A package with no third-party component is Apache-2.0.
//
// The file ends with the sha256 of every input and of its own text above that list; Fuju.Packaging.Tests recompute
// them, so the committed file cannot go stale or be edited by hand unnoticed. Running the generator twice gives the
// same bytes.

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

string root = Directory.GetCurrentDirectory();
if (!File.Exists(Path.Combine(root, "Fuju.slnx")))
{
    Console.Error.WriteLine("Run from the repository root.");
    return 64;
}

bool check = args.Contains("--check");

// The allow-list, in order of preference: where an expression offers a choice, the first allowed alternative here is
// the one the notices reproduce.
string[] allowed =
[
    "MIT", "ISC", "BSD-2-Clause", "BSD-3-Clause", "Zlib", "0BSD", "MIT-0", "Unlicense", "CC0-1.0", "BSL-1.0",
    "Apache-2.0", "Apache-2.0 WITH LLVM-exception", "Unicode-3.0", "LicenseRef-PngSuite",
];
if (args.Contains("--self-test"))
    return SelfTest();
// Licence texts for components that ship none.
var canonicalTexts = new Dictionary<string, string>
{
    ["MIT"] = "tools/licenses/texts/MIT.txt",
    ["Apache-2.0"] = "LICENSE",
    ["Zlib"] = "tools/licenses/texts/Zlib.txt",
    ["CC0-1.0"] = "tools/licenses/texts/CC0-1.0.txt",
    ["Unicode-3.0"] = "tools/licenses/texts/Unicode-3.0.txt",
};
var sections = new (string Key, string Title, string Intro)[]
{
    ("native", "The native library (the Fuju.Native.<rid> packages)",
        "Built into native/out/<target>/ and shipped in Fuju.Native.<rid>, which Native AOT links into applications.\n" +
        "The crates are those of native/Cargo.lock: every platform set together, including crates used only while\n" +
        "building, so a given platform's library contains a subset of them."),
    ("core", "The Fuju package", "Data compiled into Fuju.dll."),
    ("linux", "The Fuju.Linux package", "Code generated into Fuju.Linux.dll."),
    ("icons", "Icons and fonts", "Icon sets and fonts shipped with the framework."),
    ("repository", "The repository only", "Test data and tool inputs; in no package."),
};

var inputs = new SortedSet<string>(StringComparer.Ordinal) { "native/Cargo.lock", "tools/licenses/ThirdPartyNotices.cs" };
var errors = new List<string>();
var usedCanonical = new SortedSet<string>(StringComparer.Ordinal);

// ---- The hand-maintained list.
var components = new List<Component>();
var claimed = new Dictionary<string, Component>(StringComparer.Ordinal);
foreach (string path in Directory.GetFiles(Path.Combine(root, "tools", "licenses", "components"), "*.txt").Order(StringComparer.Ordinal))
{
    string relative = "tools/licenses/components/" + Path.GetFileName(path);
    inputs.Add(relative);
    var component = new Component { File = relative };
    string[] lines = Normalise(File.ReadAllText(path)).Split('\n');
    int i = 0;
    for (; i < lines.Length && lines[i].Length > 0; i++)
    {
        int colon = lines[i].IndexOf(':');
        if (colon < 0) { errors.Add($"{relative}: header line without a colon: {lines[i]}"); continue; }
        string key = lines[i][..colon], value = lines[i][(colon + 1)..].Trim();
        switch (key)
        {
            case "Name": component.Name = value; break;
            case "Version": component.Version = value; break;
            case "License": component.License = value; break;
            case "Source": component.Source = value; break;
            case "Section": component.Section = value; break;
            case "Crates":
                foreach (string crate in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    component.Crates.Add(crate);
                break;
            case "Notice": component.Notices.Add(value); break;
            case "Packages":
                foreach (string package in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    component.Packages.Add(package);
                break;
            default: errors.Add($"{relative}: unknown header {key}"); break;
        }
    }
    component.Text = string.Join('\n', lines[i..]).Trim('\n');
    if (component.Name.Length == 0 || component.License.Length == 0)
        errors.Add($"{relative}: Name and License are required");
    if (!sections.Any(s => s.Key == component.Section))
        errors.Add($"{relative}: Section must be one of {string.Join(", ", sections.Select(s => s.Key))}");
    if (Choose(component.License) is null)
        errors.Add($"{relative}: licence '{component.License}' is not on the allow-list");
    if (component.Packages.Count == 0)
    {
        string? package = component.Section switch { "native" => "Fuju.Native", "core" => "Fuju", "linux" => "Fuju.Linux", _ => null };
        if (package is not null)
            component.Packages.Add(package);
    }
    else if (component.Section == "repository")
        errors.Add($"{relative}: a repository-only component is in no package");
    foreach (string crate in component.Crates)
        claimed[crate] = component;
    foreach (string notice in component.Notices)
    {
        string file = notice.Split('#')[0];
        inputs.Add(file);
        string? text = ReadNotice(notice);
        if (text is null) errors.Add($"{relative}: {notice} not found");
        else component.NoticeTexts.Add(text);
    }
    components.Add(component);
}

// ---- The Rust crates.
string? registry = FindRegistry();
var crates = new List<Crate>();
foreach (Dictionary<string, string> package in ParseLock(File.ReadAllText(Path.Combine(root, "native", "Cargo.lock"))))
{
    string name = package["name"], version = package["version"];
    if (name == "fuju-native")
        continue; // Fuju's own crate.
    if (!package.ContainsKey("source"))
    {
        if (!claimed.ContainsKey(name + " " + version))
            errors.Add($"{name} {version} has no registry source and no component file claims it (Crates: in tools/licenses/components/)");
        continue;
    }
    if (!package["source"].StartsWith("registry+https://github.com/rust-lang/crates.io-index", StringComparison.Ordinal))
    {
        errors.Add($"{name} {version}: source {package["source"]} is not crates.io; describe it in a component file");
        continue;
    }
    string? directory = registry is null ? null : Path.Combine(registry, name + "-" + version);
    if (directory is null || !File.Exists(Path.Combine(directory, "Cargo.toml")))
    {
        errors.Add($"{name} {version}: not in Cargo's registry sources; run `cargo fetch --locked` in native/");
        continue;
    }
    Dictionary<string, string> manifest = ParsePackageSection(File.ReadAllText(Path.Combine(directory, "Cargo.toml")));
    string license = manifest.GetValueOrDefault("license", "");
    if (license.Length == 0)
    {
        errors.Add($"{name} {version}: no SPDX licence in Cargo.toml (license-file: {manifest.GetValueOrDefault("license-file", "none")}); its licence could not be established");
        continue;
    }
    List<string>? chosen = Choose(license);
    if (chosen is null)
    {
        errors.Add($"{name} {version}: licence '{license}' is not on the allow-list");
        continue;
    }
    var crate = new Crate(name, version, license, chosen);
    string[] files = Directory.GetFiles(directory)
        .Select(Path.GetFileName).OfType<string>()
        .Where(f => Regex.IsMatch(f, "^(LICEN[CS]E|COPYING|COPYRIGHT|NOTICE|UNLICENSE)", RegexOptions.IgnoreCase))
        .Order(StringComparer.Ordinal).ToArray();
    foreach (string id in chosen)
    {
        string? file = files.FirstOrDefault(f => Classify(f, File.ReadAllText(Path.Combine(directory, f))) == Family(id));
        if (file is null && chosen.Count == 1)
            file = files.FirstOrDefault(f => Regex.IsMatch(f, @"^(LICEN[CS]E|COPYING)(\.(txt|md))?$", RegexOptions.IgnoreCase)
                && Classify(f, File.ReadAllText(Path.Combine(directory, f))) is null);
        if (file is not null)
            crate.Texts.Add(Normalise(File.ReadAllText(Path.Combine(directory, file))).Trim('\n'));
        else if (canonicalTexts.ContainsKey(id))
        {
            usedCanonical.Add(id);
            string authors = manifest.GetValueOrDefault("authors", "");
            crate.Texts.Add($"The crate ships no {id} licence file. " +
                (authors.Length > 0 ? $"Authors: {authors}." : "Its Cargo.toml names no authors.") +
                $" The text of {id} is in \"Licence texts\" below.");
        }
        else
            errors.Add($"{name} {version}: no {id} licence file and no text for it in tools/licenses/texts/");
    }
    // An Apache NOTICE must be passed on; other notice files are kept too.
    foreach (string f in files.Where(f => Regex.IsMatch(f, "^(NOTICE|COPYRIGHT)", RegexOptions.IgnoreCase)))
        crate.Texts.Add(Normalise(File.ReadAllText(Path.Combine(directory, f))).Trim('\n'));
    crates.Add(crate);
}
foreach (string crate in claimed.Keys)
{
    if (!File.ReadAllText(Path.Combine(root, "native", "Cargo.lock")).Contains($"name = \"{crate.Split(' ')[0]}\"\nversion = \"{crate.Split(' ')[1]}\"", StringComparison.Ordinal))
        errors.Add($"{claimed[crate].File} claims {crate}, which is not in native/Cargo.lock");
}

if (errors.Count > 0)
{
    foreach (string error in errors)
        Console.Error.WriteLine("error: " + error);
    return 1;
}

// ---- The file.
var o = new StringBuilder();
o.Append("THIRD-PARTY NOTICES\n\n");
o.Append("Fuju is licensed under the Apache License, Version 2.0 (LICENSE, NOTICE). It contains, or is built from, the\n");
o.Append("third-party components below, each under its own licence. Where a component offers a choice of licences, Fuju\n");
o.Append("uses it under the one named after \"used under\", and its notice for that licence is reproduced.\n\n");
o.Append("This file is generated by tools/licenses/ThirdPartyNotices.cs from native/Cargo.lock and\n");
o.Append("tools/licenses/components/; do not edit it by hand.\n");

// The packages' licence expressions: Fuju's own licence and every licence of what each contains.
var packageLicences = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
void AddLicences(string package, IEnumerable<string> ids)
{
    if (!packageLicences.TryGetValue(package, out SortedSet<string>? set))
        packageLicences[package] = set = new SortedSet<string>(Comparer<string>.Create((a, b) => Array.IndexOf(allowed, a).CompareTo(Array.IndexOf(allowed, b))));
    foreach (string id in ids)
        set.Add(id);
}
foreach (Component c in components)
    foreach (string package in c.Packages)
        AddLicences(package, Choose(c.License)!);
foreach (Crate c in crates)
    AddLicences("Fuju.Native", c.Chosen);
o.Append("\nThe licence expression of each package that contains third-party components (src/Fuju.Pack.targets reads these\n");
o.Append("lines; every other package is Apache-2.0):\n\n");
foreach ((string package, SortedSet<string> ids) in packageLicences)
    o.Append("Package licence of ").Append(package).Append(": ")
     .Append(string.Join(" AND ", new[] { "Apache-2.0" }.Concat(ids.Where(id => id != "Apache-2.0")))).Append('\n');

foreach ((string key, string title, string intro) in sections)
{
    o.Append("\n\n").Append(Rule('=')).Append(title).Append('\n').Append(Rule('=')).Append('\n').Append(intro).Append('\n');
    List<Component> mine = components.Where(c => c.Section == key).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
    List<Crate> mineCrates = key == "native" ? crates.OrderBy(c => c.Name, StringComparer.Ordinal).ThenBy(c => c.Version, StringComparer.Ordinal).ToList() : [];
    if (mine.Count == 0 && mineCrates.Count == 0)
    {
        o.Append("\nNone.\n");
        continue;
    }
    foreach (Component c in mine)
    {
        o.Append('\n').Append(Rule('-')).Append(c.Name).Append(c.Version.Length > 0 ? " " + c.Version : "").Append('\n');
        o.Append("Licence: ").Append(c.License).Append(Used(c.License)).Append('\n');
        if (c.Source.Length > 0) o.Append("Source: ").Append(c.Source).Append('\n');
        if (c.Crates.Count > 0) o.Append("Crates: ").Append(string.Join(", ", c.Crates)).Append('\n');
        if (c.Packages.Count > 0) o.Append("In: ").Append(string.Join(", ", c.Packages)).Append('\n');
        if (c.Text.Length > 0) o.Append('\n').Append(c.Text).Append('\n');
        foreach (string text in c.NoticeTexts.Distinct())
            o.Append('\n').Append(text).Append('\n');
    }
    if (mineCrates.Count > 0)
    {
        o.Append('\n').Append(Rule('-')).Append("Crates from crates.io (").Append(mineCrates.Count).Append(")\n\n");
        foreach (Crate c in mineCrates)
            o.Append(c.Name).Append(' ').Append(c.Version).Append(": ").Append(c.License).Append(Used(c.License)).Append('\n');
        // Crates whose notices are the same text share one copy.
        foreach (IGrouping<string, Crate> group in mineCrates.GroupBy(c => string.Join("\n\n", c.Texts.Distinct())).OrderBy(g => g.First().Name, StringComparer.Ordinal))
        {
            o.Append('\n').Append(Rule('-'));
            o.Append(string.Join(", ", group.Select(c => c.Name + " " + c.Version))).Append('\n').Append('\n');
            o.Append(group.Key).Append('\n');
        }
    }
}

if (usedCanonical.Count > 0)
{
    o.Append("\n\n").Append(Rule('=')).Append("Licence texts\n").Append(Rule('='));
    foreach (string id in usedCanonical)
    {
        inputs.Add(canonicalTexts[id]);
        o.Append('\n').Append(Rule('-')).Append(id).Append('\n').Append('\n')
         .Append(Normalise(File.ReadAllText(Path.Combine(root, canonicalTexts[id]))).Trim('\n')).Append('\n');
    }
}

string body = o.ToString();
var stamp = new StringBuilder("\n\n").Append(Rule('=')).Append("Inputs (sha256, line endings as LF)\n");
foreach (string input in inputs)
    stamp.Append(Sha256(Normalise(File.ReadAllText(Path.Combine(root, input))))).Append("  ").Append(input).Append('\n');
stamp.Append(Sha256(body)).Append("  (this file above the inputs)\n");
string output = body + stamp;

string target = Path.Combine(root, "THIRD-PARTY-NOTICES");
if (check)
{
    if (!File.Exists(target) || Normalise(File.ReadAllText(target)) != output)
    {
        Console.Error.WriteLine("THIRD-PARTY-NOTICES is stale: run dotnet run --file tools/licenses/ThirdPartyNotices.cs");
        return 1;
    }
    Console.WriteLine($"THIRD-PARTY-NOTICES is current: {crates.Count} crates, {components.Count} other components.");
    return 0;
}
File.WriteAllText(target, output);
Console.WriteLine($"Wrote THIRD-PARTY-NOTICES: {crates.Count} crates, {components.Count} other components, {output.Length / 1024} KB.");
return 0;

// ---- Helpers.

static string Rule(char c) => new string(c, 100) + "\n";

static string Normalise(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('﻿');

static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

string Used(string expression)
{
    List<string> chosen = Choose(expression)!;
    return chosen.Count == 1 && chosen[0] == expression.Trim() ? "" : " (used under " + string.Join(" AND ", chosen) + ")";
}

string? ReadNotice(string notice)
{
    string[] parts = notice.Split('#', 2);
    string path = Path.Combine(root, parts[0]);
    if (!File.Exists(path)) return null;
    string text = Normalise(File.ReadAllText(path));
    if (parts.Length == 1) return text.Trim('\n');
    Match m = Regex.Match(text, "<copyright>(.*?)</copyright>", RegexOptions.Singleline);
    if (!m.Success) return null;
    // The element's lines, without the XML indentation.
    string[] lines = m.Groups[1].Value.Trim('\n').Split('\n');
    int indent = lines.Where(l => l.Trim().Length > 0).Min(l => l.Length - l.TrimStart().Length);
    return string.Join('\n', lines.Select(l => l.Length >= indent ? l[indent..] : l.Trim())).TrimEnd()
        .Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
}

// The licence family a file holds, from its name or else its text; null when neither says.
static string? Classify(string file, string text)
{
    string upper = file.ToUpperInvariant();
    if (upper.Contains("APACHE")) return "Apache";
    if (upper.Contains("MIT")) return "MIT";
    if (upper.Contains("ZLIB")) return "Zlib";
    if (upper.Contains("BSD")) return "BSD";
    if (upper.Contains("UNLICENSE")) return "Unlicense";
    if (upper.Contains("UNICODE")) return "Unicode";
    if (upper.Contains("CC0")) return "CC0";
    if (upper.Contains("BOOST") || upper.Contains("BSL")) return "BSL";
    if (upper.StartsWith("NOTICE", StringComparison.Ordinal) || upper.StartsWith("COPYRIGHT", StringComparison.Ordinal)) return "Notice";
    if (text.Contains("Apache License", StringComparison.Ordinal) && text.Contains("Version 2.0", StringComparison.Ordinal)) return "Apache";
    if (text.Contains("Permission is hereby granted, free of charge", StringComparison.Ordinal)) return "MIT";
    if (text.Contains("This software is provided 'as-is'", StringComparison.Ordinal)) return "Zlib";
    if (text.Contains("Redistribution and use in source and binary forms", StringComparison.Ordinal)) return "BSD";
    if (text.Contains("This is free and unencumbered software", StringComparison.Ordinal)) return "Unlicense";
    if (text.Contains("UNICODE LICENSE", StringComparison.OrdinalIgnoreCase)) return "Unicode";
    if (text.Contains("Permission to use, copy, modify, and/or distribute", StringComparison.Ordinal)) return "ISC";
    return null;
}

static string Family(string id) => id switch
{
    "Apache-2.0" or "Apache-2.0 WITH LLVM-exception" => "Apache",
    "MIT" or "MIT-0" => "MIT",
    "BSD-2-Clause" or "BSD-3-Clause" => "BSD",
    "ISC" or "0BSD" => "ISC",
    "Unicode-3.0" => "Unicode",
    "CC0-1.0" => "CC0",
    "BSL-1.0" => "BSL",
    _ => id,
};

// The licences an SPDX expression is used under, or null when it cannot be satisfied from the allow-list.
List<string>? Choose(string expression)
{
    var tokens = Regex.Matches(expression.Replace("/", " OR "), @"\(|\)|[^\s()]+").Select(m => m.Value).ToList();
    int at = 0;
    List<string>? result = ParseOr();
    return at == tokens.Count ? result : null;

    List<string>? ParseOr()
    {
        List<string>? best = ParseAnd();
        while (at < tokens.Count && tokens[at] == "OR")
        {
            at++;
            List<string>? next = ParseAnd();
            if (best is null || (next is not null && Rank(next) < Rank(best)))
                best = next;
        }
        return best;
    }

    List<string>? ParseAnd()
    {
        List<string>? all = ParseAtom();
        while (at < tokens.Count && tokens[at] == "AND")
        {
            at++;
            List<string>? next = ParseAtom();
            all = all is null || next is null ? null : all.Concat(next).Distinct().ToList();
        }
        return all;
    }

    List<string>? ParseAtom()
    {
        if (at >= tokens.Count) return null;
        if (tokens[at] == "(")
        {
            at++;
            List<string>? inner = ParseOr();
            if (at >= tokens.Count || tokens[at] != ")") return null;
            at++;
            return inner;
        }
        string id = tokens[at++];
        if (at + 1 < tokens.Count && tokens[at] == "WITH")
        {
            id += " WITH " + tokens[at + 1];
            at += 2;
        }
        return allowed.Contains(id) ? [id] : null;
    }

    int Rank(List<string> ids) => ids.Max(id => Array.IndexOf(allowed, id)) * 100 + ids.Count;
}

static string? FindRegistry()
{
    string home = Environment.GetEnvironmentVariable("CARGO_HOME") is { Length: > 0 } cargo ? cargo
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cargo");
    string src = Path.Combine(home, "registry", "src");
    return Directory.Exists(src) ? Directory.GetDirectories(src, "index.crates.io-*").Order(StringComparer.Ordinal).FirstOrDefault() : null;
}

// The [[package]] tables of a Cargo.lock: their string keys.
static List<Dictionary<string, string>> ParseLock(string text)
{
    var packages = new List<Dictionary<string, string>>();
    Dictionary<string, string>? current = null;
    foreach (string line in Normalise(text).Split('\n'))
    {
        if (line == "[[package]]") packages.Add(current = []);
        else if (line.StartsWith('[')) current = null;
        else if (current is not null && Regex.Match(line, "^([a-z]+) = \"(.*)\"$") is { Success: true } m)
            current[m.Groups[1].Value] = m.Groups[2].Value;
    }
    return packages;
}

// license, license-file and authors of a published Cargo.toml's [package] table.
static Dictionary<string, string> ParsePackageSection(string text)
{
    var values = new Dictionary<string, string>();
    string[] lines = Normalise(text).Split('\n');
    bool inPackage = false;
    for (int i = 0; i < lines.Length; i++)
    {
        string line = lines[i].Trim();
        if (line.StartsWith('[')) { inPackage = line == "[package]"; continue; }
        if (!inPackage) continue;
        if (Regex.Match(line, "^(license|license-file) = \"(.*)\"$") is { Success: true } m)
            values[m.Groups[1].Value] = m.Groups[2].Value;
        else if (line.StartsWith("authors = [", StringComparison.Ordinal))
        {
            var array = new StringBuilder(line);
            while (!array.ToString().Contains(']') && ++i < lines.Length)
                array.Append(lines[i].Trim());
            values["authors"] = string.Join(", ", Regex.Matches(array.ToString(), "\"((?:[^\"\\\\]|\\\\.)*)\"").Select(a => a.Groups[1].Value));
        }
    }
    return values;
}

int SelfTest()
{
    (string Expression, string? Expected)[] cases =
    [
        ("MIT", "MIT"),
        ("MIT OR Apache-2.0", "MIT"),
        ("Apache-2.0 OR MIT", "MIT"),
        ("MIT/Apache-2.0", "MIT"),
        ("Apache-2.0", "Apache-2.0"),
        ("MIT OR Apache-2.0 OR LGPL-2.1-or-later", "MIT"),
        ("LGPL-2.1-or-later OR Apache-2.0", "Apache-2.0"),
        ("(MIT OR Apache-2.0) AND Unicode-3.0", "MIT AND Unicode-3.0"),
        ("Apache-2.0 WITH LLVM-exception OR Apache-2.0 OR MIT", "MIT"),
        ("Apache-2.0 WITH LLVM-exception", "Apache-2.0 WITH LLVM-exception"),
        ("GPL-3.0-only", null),
        ("MPL-2.0", null),
        ("LGPL-2.1-or-later", null),
        ("MIT AND GPL-2.0-only", null),
        ("Apache-2.0 WITH Classpath-exception-2.0", null),
        ("NOASSERTION", null),
        ("", null),
        ("(MIT", null),
    ];
    int failed = 0;
    foreach ((string expression, string? expected) in cases)
    {
        List<string>? chosen = Choose(expression);
        string? actual = chosen is null ? null : string.Join(" AND ", chosen);
        if (actual != expected)
        {
            failed++;
            Console.Error.WriteLine($"'{expression}': expected {expected ?? "rejected"}, got {actual ?? "rejected"}");
        }
    }
    Console.WriteLine(failed == 0 ? $"SELF-TEST PASS ({cases.Length} expressions)" : $"SELF-TEST FAIL ({failed})");
    return failed == 0 ? 0 : 1;
}

sealed class Component
{
    public string File = "", Name = "", Version = "", License = "", Source = "", Section = "", Text = "";
    public List<string> Crates = [], Notices = [], NoticeTexts = [], Packages = [];
}

sealed record Crate(string Name, string Version, string License, List<string> Chosen)
{
    public List<string> Texts { get; } = [];
}
