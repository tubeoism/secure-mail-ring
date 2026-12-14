// Module hooks for running packages/core TypeScript directly under node --experimental-strip-types:
// extensionless relative imports resolve to .ts (or /index.ts), and valibot resolves to a stub.
import { existsSync, statSync } from "node:fs";
import { URL, fileURLToPath, pathToFileURL } from "node:url";

const stub = new URL("./valibot-stub.mjs", import.meta.url).href;

export async function resolve(specifier, context, next) {
  if (specifier === "valibot") return { url: stub, shortCircuit: true };
  if ((specifier.startsWith("./") || specifier.startsWith("../")) && context.parentURL) {
    const base = fileURLToPath(new URL(specifier, context.parentURL));
    for (const candidate of [base, `${base}.ts`, `${base}/index.ts`]) {
      if (existsSync(candidate) && statSync(candidate).isFile()) {
        return { url: pathToFileURL(candidate).href, shortCircuit: true };
      }
    }
  }
  return next(specifier, context);
}
