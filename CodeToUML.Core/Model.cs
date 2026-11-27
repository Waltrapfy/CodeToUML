namespace CodeToUML.Core;

public enum NodeKind { Class, Interface, Struct, Enum }
public enum RelationKind { Inheritance, Implementation }

public sealed record TypeNode(
    string Id, string Name, string? Namespace,
    NodeKind Kind, bool IsExternal, IReadOnlyList<string> SourceFiles);

public sealed record Relation(string FromId, string ToId, RelationKind Kind);

public sealed class DiagramModel
{
    public List<TypeNode> Nodes { get; } = new();
    public List<Relation> Relations { get; } = new();
}
