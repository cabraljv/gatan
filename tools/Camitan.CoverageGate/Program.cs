using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: Camitan.CoverageGate <coverage.cobertura.xml> <assembly-prefix>");
    return 2;
}

if (!File.Exists(args[0]))
{
    Console.Error.WriteLine($"Coverage report not found: {args[0]}");
    return 2;
}

var document = XDocument.Load(args[0]);
var packages = document.Descendants("package")
    .Where(element => ((string?)element.Attribute("name"))?.StartsWith(args[1], StringComparison.Ordinal) == true)
    .ToArray();
var lines = packages.SelectMany(package => package.Descendants("class")).SelectMany(type => type.Descendants("line")).ToArray();
if (lines.Length == 0)
{
    Console.Error.WriteLine($"Coverage report contains no classes for assembly prefix '{args[1]}'.");
    return 2;
}

var linesCovered = lines.Count(element => (int?)element.Attribute("hits") > 0);
var linesValid = lines.Length;
var lineRate = linesValid == 0 ? 0d : (double)linesCovered / linesValid;
var percent = (lineRate * 100).ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "%";
Console.WriteLine($"Line coverage for '{args[1]}': {percent}.");
if (lineRate < 0.90)
{
    Console.Error.WriteLine($"Line coverage for '{args[1]}' is {percent}; minimum is 90%.");
    return 1;
}

return 0;
