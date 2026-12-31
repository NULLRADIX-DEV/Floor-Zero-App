import type { FieldProblem } from '../../api/types.gen';

export const problemAt = (problems: readonly FieldProblem[], field: string) =>
  problems
    .filter((problem) => problem.field === field)
    .map((problem) => problem.text)
    .join(' ') || undefined;

export const lineProblems = (problems: readonly FieldProblem[], field: string) =>
  problems.filter((problem) => problem.field === field);
