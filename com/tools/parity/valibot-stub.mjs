// Stand-in for valibot: the parity generator only calls pure functions of packages/core, which never
// validate at run time, so schema builders just need to exist. Avoids an npm install for this tool.
const chain = new Proxy(function () {}, {
  get: (_t, prop) => (prop === "then" ? undefined : chain),
  apply: () => chain,
});
export default chain;
export const __stub = true;
const names = [
  "array", "boolean", "integer", "literal", "maxLength", "minLength", "minValue", "nullable", "number",
  "object", "optional", "partial", "picklist", "pipe", "regex", "safeParse", "strictObject", "string",
  "union", "variant", "record", "check", "transform", "parse", "is", "tuple", "unknown", "any", "maxValue",
  "length", "nonEmpty", "trim", "isoDateTime", "isoTimestamp", "fallback", "lazy", "custom", "brand",
  "readonly", "flatten", "nullish", "enum", "enum_", "instance", "date", "never", "description",
];
export const { array, boolean, integer, literal, maxLength, minLength, minValue, nullable, number,
  object, optional, partial, picklist, pipe, regex, safeParse, strictObject, string, union, variant,
  record, check, transform, parse, is, tuple, unknown, any, maxValue, length, nonEmpty, trim,
  isoDateTime, isoTimestamp, fallback, lazy, custom, brand, readonly, flatten, nullish, instance, date,
  never, description } = Object.fromEntries(names.map((n) => [n, chain]));
