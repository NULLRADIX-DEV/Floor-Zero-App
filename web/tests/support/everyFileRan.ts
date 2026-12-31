import type { Reporter, TestModule, TestSpecification } from 'vitest/node';

const nameOf = (project: string, file: string) => `${project} ${file}`;

// A page that does not get ready drops the files still waiting, and the summary looks nearly green
export class EveryFileRan implements Reporter {
  #asked: readonly TestSpecification[] = [];

  onTestRunStart(asked: readonly TestSpecification[]): void {
    this.#asked = asked;
  }

  onTestRunEnd(modules: readonly TestModule[]): void {
    const ran = new Set(
      modules
        .filter((module) => !['pending', 'queued'].includes(module.state()))
        .map((module) => nameOf(module.project.name, module.moduleId)),
    );
    const left = this.#asked
      .map((spec) => nameOf(spec.project.name, spec.moduleId))
      .filter((name) => !ran.has(name));
    if (!left.length) return;
    process.exitCode = 1;
    console.error(
      `\n!!! INCOMPLETE RUN: ${left.length} of ${this.#asked.length} test files did not run !!!\n` +
        left.join('\n'),
    );
  }
}

export default EveryFileRan;
