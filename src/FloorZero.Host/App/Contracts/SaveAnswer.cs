namespace FloorZero.Host.App.Contracts;

// Field with its group, person.name. Entry is the line of a list
public sealed record FieldProblem(string Field, int? Entry, string Text);

public sealed record SaveAnswer(IReadOnlyList<FieldProblem> Problems);
