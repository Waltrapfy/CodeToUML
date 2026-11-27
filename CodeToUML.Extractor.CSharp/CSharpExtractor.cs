namespace CodeToUML.Extractor.CSharp;

using CodeToUML.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

public sealed class CSharpExtractor
{
    private static readonly string[] IgnoredFolders = { "bin", "obj", "Library", "Temp" };

    public DiagramModel Extract(string folder)
    {
        folder = Path.GetFullPath(folder);
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"Ordner nicht gefunden: {folder}");

        var trees = ParseFiles(folder);

        var compilation = CSharpCompilation.Create(
            "Analyse",
            trees,
            new[] { MetadataReference.CreateFromFile(typeof(object).Assembly.Location) });

        // Pass 1: alle Typen aus deinem Quellcode als Knoten
        var symbols = GetAllTypes(compilation.Assembly.GlobalNamespace)
            .Where(s => ToNodeKind(s.TypeKind) != null)
            .ToList();

        var nodes = new Dictionary<string, TypeNode>();
        foreach (var symbol in symbols)
        {
            var node = CreateNode(symbol, isExternal: false, fallbackKind: NodeKind.Class);
            nodes[node.Id] = node;
        }

        // Pass 2: Beziehungen, dabei ggf. externe Knoten anlegen
        var relations = new List<Relation>();
        foreach (var symbol in symbols)
        {
            var fromId = IdOf(symbol);

            if (symbol.BaseType is { } baseType && !IsImplicitBase(baseType))
                AddRelation(fromId, baseType, RelationKind.Inheritance, NodeKind.Class);

            var interfaceRelation = symbol.TypeKind == TypeKind.Interface
                ? RelationKind.Inheritance
                : RelationKind.Implementation;

            foreach (var iface in symbol.Interfaces)
            {
                if (symbol.IsRecord && IdOf(iface) == "System.IEquatable<T>")
                    continue;   // vom Compiler erzeugt, nicht im Quelltext

                AddRelation(fromId, iface, interfaceRelation, NodeKind.Interface);
            }
        }

        var model = new DiagramModel();
        model.Nodes.AddRange(nodes.Values);
        model.Relations.AddRange(relations);
        return model;

        void AddRelation(string fromId, INamedTypeSymbol target, RelationKind kind, NodeKind fallback)
        {
            var toId = IdOf(target);
            if (!nodes.ContainsKey(toId))
                nodes[toId] = CreateNode(target, isExternal: true, fallbackKind: fallback);
            relations.Add(new Relation(fromId, toId, kind));
        }
    }
    private static List<SyntaxTree> ParseFiles(string folder)
    {
        var trees = new List<SyntaxTree>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        {
            if (IsIgnored(path, folder)) continue;
            trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(path), path: path));
        }
        return trees;
    }

    private static bool IsIgnored(string path, string root)
    {
        var relative = Path.GetRelativePath(root, path);
        var parts = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Take(parts.Length - 1)
            .Any(p => IgnoredFolders.Contains(p, StringComparer.OrdinalIgnoreCase));
    }
    
    private static IEnumerable<INamedTypeSymbol> GetAllTypes(INamespaceSymbol ns)
    {
        foreach (var type in ns.GetTypeMembers())
        foreach (var t in WithNested(type))
            yield return t;

        foreach (var child in ns.GetNamespaceMembers())
        foreach (var t in GetAllTypes(child))
            yield return t;
    }

    private static IEnumerable<INamedTypeSymbol> WithNested(INamedTypeSymbol type)
    {
        yield return type;
        foreach (var nested in type.GetTypeMembers())
        foreach (var t in WithNested(nested))
            yield return t;
    }
    
    private static NodeKind? ToNodeKind(TypeKind kind) => kind switch
    {
        TypeKind.Class => NodeKind.Class,
        TypeKind.Interface => NodeKind.Interface,
        TypeKind.Struct => NodeKind.Struct,
        TypeKind.Enum => NodeKind.Enum,
        _ => null   // z. B. Delegates, die wir (noch) nicht zeigen
    };

    private static bool IsImplicitBase(INamedTypeSymbol type) =>
        type.SpecialType is SpecialType.System_Object
            or SpecialType.System_ValueType
            or SpecialType.System_Enum;

    private static string IdOf(INamedTypeSymbol type) =>
        type.OriginalDefinition.ToDisplayString();

    private static TypeNode CreateNode(INamedTypeSymbol symbol, bool isExternal, NodeKind fallbackKind)
    {
        var kind = ToNodeKind(symbol.TypeKind) ?? fallbackKind;
        var ns = symbol.ContainingNamespace;
        var files = symbol.DeclaringSyntaxReferences
            .Select(r => r.SyntaxTree.FilePath)
            .Distinct()
            .ToList();

        return new TypeNode(
            Id: IdOf(symbol),
            Name: symbol.Name,
            Namespace: ns == null || ns.IsGlobalNamespace ? null : ns.ToDisplayString(),
            Kind: kind,
            IsExternal: isExternal,
            SourceFiles: files);
    }
}
