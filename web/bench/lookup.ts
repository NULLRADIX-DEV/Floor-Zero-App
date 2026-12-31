// parts that may not be written yet, found by their file
export async function lookup<Module>(
  modules: Record<string, () => Promise<Module>>,
  path: string,
): Promise<Module> {
  const load = modules[path];
  if (!load) throw new Error(`needs ${path.replace('..', 'web')}`);
  return load();
}
