using CodeToUML.Extractor.CSharp;

var folder = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
var model = new CSharpExtractor().Extract(folder);

foreach (var n in model.Nodes)
    Console.WriteLine($"{n.Kind,-9} {n.Id}{(n.IsExternal ? "  (extern)" : "")}");

Console.WriteLine();
foreach (var r in model.Relations)
    Console.WriteLine($"{r.FromId} --{r.Kind}--> {r.ToId}");