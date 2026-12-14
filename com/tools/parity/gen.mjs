// Generates com/tests/SecureMailRing.Core.Tests/Fixtures/parity.json from the TypeScript core, so the
// C# port is checked against the reference implementation on the same inputs.
// Run from the repo root:  node --experimental-strip-types --import ./com/tools/parity/register.mjs com/tools/parity/gen.mjs
import { writeFileSync, mkdirSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { stdout } from "node:process";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const core = resolve(here, "../../../packages/core/src");
const load = (m) => import(`file://${core}/${m}.ts`);

const norm = await load("normalize");
const att = await load("attachments");
const look = await load("lookalike");
const match = await load("match");
const sug = await load("suggest");

// Deterministic PRNG (mulberry32) so the fixture file only changes when the TS core does.
let seed = 0x5eed1234;
const rnd = () => {
  seed |= 0;
  seed = (seed + 0x6d2b79f5) | 0;
  let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
  t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
  return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
};
const pick = (xs) => xs[Math.floor(rnd() * xs.length)];
const word = (alphabet, min, max) => {
  const n = min + Math.floor(rnd() * (max - min + 1));
  let s = "";
  for (let i = 0; i < n; i++) s += pick(alphabet);
  return s;
};

const ascii = [..."abcdefghijklmnopqrstuvwxyz0123456789-"];
const mixed = [
  ...ascii,
  ..."ABCDEFXYZ",
  ..."đăâêôơưáàảãạéèếềệíóòồởúùữýĐÂ",
  ..."аеорсухіј",
  ..."ονρ",
  "ı",
  "ɑ",
  "rn",
  "vv",
  "_",
  " ",
];
const nameChars = [...ascii, ..."ABC _.()[]-", ..."đáàếệôưĐ", " ", "́"];

const fixed = {
  addresses: [
    "",
    " ",
    "a@b",
    "A@B.VN",
    "x@@y.vn",
    "@y.vn",
    "x@",
    "x@.vn",
    "x@y..vn",
    "x@y.vn.",
    " Nguyen.Van@ABCcorp.VN ",
    "chị@bücher.de",
    "user@xn--bcher-kva.de",
    "a b@c.vn",
    "user@ex ample.com",
    `${"a".repeat(250)}@b.vn`,
    `x@${"a".repeat(64)}.vn`,
    "x@münchen.de",
    "ke.toan@côngty.vn",
    "x@ЕXAMPLE.com",
    "x@á.vn",
  ],
  domains: [
    "abccorp.vn",
    "*.abccorp.vn",
    "ABC.com.vn.",
    "bücher.de",
    "xn--bcher-kva.de",
    "a..b",
    "",
    ".",
    "a b.vn",
    "côngty.vn",
  ],
  punycode: [
    "bücher",
    "münchen",
    "công-ty",
    "đại-học",
    "日本語",
    "abc",
    "ü",
    "ñandú",
    "Ελληνικά",
    "кириллица",
  ],
  tokens: [
    ["DA2024", "Bao cao DA2024.pdf"],
    ["DA2024", "BaocaoDA2024.pdf"],
    ["DA2024", "DA20245.pdf"],
    ["Dự án A", "du an a - tong hop.xlsx"],
    ["Đ-01", "d-01 bien ban.docx"],
    ["ABC", "abc"],
    ["ABC", "xabc"],
    [" ", "anything"],
    ["[KT]", "[kt] hop dong.pdf"],
    ["KT", "KT_hop_dong.pdf"],
    ["kt", "_kt_"],
    ["Hợp đồng", "hop dong.pdf"],
  ],
  labels: [
    "abccorp",
    "abcc0rp",
    "аbccorp",
    "abc-corp",
    "rnicrosoft",
    "vvalmart",
    "ɑpple",
    "đông-á",
    "go0gle",
    "paypa1",
  ],
  registrable: [
    "abccorp.vn",
    "mail.abccorp.com.vn",
    "abccorp.com",
    "a.b.c.co.uk",
    "x.gov.vn",
    "vn",
    "localhost",
    "sub.abccorp.edu.vn",
    "abccorp.org.vn",
    "deep.sub.example.net",
  ],
  distance: [
    ["abccorp", "abccrop", 1],
    ["abccorp", "abccorp", 0],
    ["abccorp", "abcorp", 1],
    ["kitten", "sitting", 2],
    ["kitten", "sitting", 3],
    ["ab", "ba", 1],
    ["abcd", "badc", 2],
    ["", "abc", 3],
    ["", "abc", 2],
    ["đông", "dong", 1],
  ],
};

const cases = {
  normalizeAddress: [],
  normalizeDomain: [],
  punycodeEncode: [],
  punycodeDecode: [],
  foldForMatch: [],
  tokenMatches: [],
  skeleton: [],
  labelView: [],
  splitRegistrable: [],
  withinDistance: [],
  scenarios: [],
};

const res = (r) => (r.ok ? { ok: true, value: r.value } : { ok: false, error: r.error.code });

const addresses = [...fixed.addresses];
for (let i = 0; i < 300; i++)
  addresses.push(
    `${word(mixed, 0, 8)}@${word(mixed, 0, 6)}.${pick(["vn", "com", "com.vn", "de", ""])}`,
  );
for (const a of addresses)
  cases.normalizeAddress.push({ input: a, ...res(norm.normalizeAddress(a)) });

const domains = [...fixed.domains];
for (let i = 0; i < 200; i++) domains.push(`${word(mixed, 0, 7)}.${word(ascii, 0, 4)}`);
for (const d of domains) cases.normalizeDomain.push({ input: d, ...res(norm.normalizeDomain(d)) });

const labels = [...fixed.punycode];
for (let i = 0; i < 200; i++) labels.push(norm.canonicalText(word(mixed, 1, 12)));
for (const l of labels) {
  const encoded = norm.punycodeEncode(l);
  cases.punycodeEncode.push({ input: l, output: encoded });
  cases.punycodeDecode.push({ input: encoded, output: norm.punycodeDecode(encoded) });
}
for (const bad of ["", "-", "99999999999", "zz-", "a-b-"])
  cases.punycodeDecode.push({ input: bad, output: norm.punycodeDecode(bad) });

const names = [];
for (let i = 0; i < 200; i++) names.push(word(nameChars, 0, 20));
for (const n of [...names, ...fixed.tokens.map((t) => t[1])])
  cases.foldForMatch.push({ input: n, output: att.foldForMatch(n) });

const tokenPairs = [...fixed.tokens];
for (let i = 0; i < 300; i++) {
  const token = word(nameChars, 1, 5);
  const file =
    rnd() < 0.5
      ? `${word(nameChars, 0, 6)}${token}${word(nameChars, 0, 6)}.pdf`
      : word(nameChars, 0, 15);
  tokenPairs.push([token, file]);
}
for (const [token, file] of tokenPairs)
  cases.tokenMatches.push({ token, file, output: att.tokenMatches(token, file) });

const lab = [...fixed.labels];
for (let i = 0; i < 200; i++) lab.push(word(mixed, 1, 10));
for (const l of lab) {
  cases.skeleton.push({ input: l, output: look.skeleton(l) });
  cases.labelView.push({ input: l, output: look.labelView(l) });
}

const regs = [...fixed.registrable];
for (let i = 0; i < 100; i++)
  regs.push(
    [...Array(1 + Math.floor(rnd() * 4))].map(() => word(ascii, 1, 5)).join(".") +
      "." +
      pick(["vn", "com.vn", "co.uk", "com", "org.vn", "net"]),
  );
for (const d of regs) cases.splitRegistrable.push({ input: d, ...look.splitRegistrable(d) });

const dist = [...fixed.distance];
for (let i = 0; i < 300; i++) {
  const a = word([..."abcdefgh", "đ", "ô"], 0, 10);
  let b = [...a];
  const edits = Math.floor(rnd() * 4);
  for (let k = 0; k < edits; k++) {
    const op = Math.floor(rnd() * 4);
    const at = Math.floor(rnd() * (b.length + 1));
    if (op === 0) b.splice(at, 0, pick([..."abcdefgh"]));
    else if (op === 1 && b.length) b.splice(Math.min(at, b.length - 1), 1);
    else if (op === 2 && b.length) b[Math.min(at, b.length - 1)] = pick([..."abcdefgh"]);
    else if (op === 3 && b.length > 1) {
      const j = Math.min(at, b.length - 2);
      [b[j], b[j + 1]] = [b[j + 1], b[j]];
    }
  }
  dist.push([a, b.join(""), Math.floor(rnd() * 3)]);
}
for (const [a, b, max] of dist)
  cases.withinDistance.push({ a, b, max, output: look.withinDistance(a, b, max) });

// Scenario cases: rings and a snapshot, checked for outsiders, attachments, look-alikes and suggestion.
const NOW = "2026-12-14T00:00:00Z";
const ring = (id, members, extra = {}) => ({
  id,
  name: id,
  subjectTag: `[${id}]`,
  members,
  internalDomain: extra.internalDomain ?? "allow",
  attachments: {
    tokens: extra.tokens ?? [],
    mode: "any",
    ignoreInline: extra.ignoreInline ?? true,
    exemptExtensions: extra.exempt ?? [".ics", ".vcf"],
  },
  expiresAt: extra.expiresAt ?? null,
});
const m = (kind, value) => ({ kind, value });
const rcpt = (address, displayName = "", resolved = true) => ({ address, displayName, resolved });
const file = (name, isInline = false, kind = "file") => ({ name, isInline, kind });

const rings = [
  ring(
    "KH-ABC",
    [m("domain", "abccorp.vn"), m("address", "ke.toan@xyz.com"), m("subdomains", "*.abcgroup.com")],
    { tokens: ["ABC", "Dự án ABC"] },
  ),
  ring("KH-XYZ", [m("domain", "xyz.com.vn"), m("domain", "partner.vn")], {
    tokens: ["XYZ"],
    internalDomain: "warn",
  }),
  ring("KH-OLD", [m("domain", "oldclient.vn")], { tokens: ["OLD"], expiresAt: "2025-01-01" }),
  ring("KH-STRICT", [m("address", "ceo@target.vn")], {
    internalDomain: "outsider",
    tokens: ["T1", "ABC"],
    ignoreInline: false,
    exempt: ["txt"],
  }),
];
const recipients = [
  "a@abccorp.vn",
  "b@ABCCORP.VN",
  "x@mail.abcgroup.com",
  "x@abcgroup.com",
  "ke.toan@xyz.com",
  "khac@xyz.com",
  "c@xyz.com.vn",
  "d@partner.vn",
  "e@oldclient.vn",
  "ceo@target.vn",
  "f@target.vn",
  "dong.nghiep@kiemtoan.vn",
  "g@abccrop.vn",
  "h@abc-corp.vn",
  "i@аbccorp.vn",
  "j@abccorp.com",
  "k@xyz.vn",
  "l@kiemtoan.com",
  "m@kiemtoan-vn.com",
  "n@partnar.vn",
  "Nguyễn Văn A",
  "",
  "o@gmail.com",
  "p@abccorp.vn.evil.com",
];
const fileNames = [
  "Bao cao ABC.pdf",
  "baocaoABC.pdf",
  "XYZ hop dong.docx",
  "OLD_2024.xlsx",
  "lich.ics",
  "notes.txt",
  "image001.png",
  "Dự án ABC - KH.pptx",
  "T1-ke-hoach.pdf",
  "random.zip",
];
const now = new Date(NOW);
const suggestRing = sug.createSuggestRing(() => now);

for (let i = 0; i < 120; i++) {
  const take = (n) =>
    [...Array(n)].map(() => {
      const a = pick(recipients);
      return rcpt(a, a.includes("@") ? "" : a, a.includes("@"));
    });
  const snapshot = {
    from: pick(["toi@kiemtoan.vn", "toi@kiemtoan.vn", "toi@abccorp.vn", ""]),
    subject: "",
    to: take(1 + Math.floor(rnd() * 3)),
    cc: take(Math.floor(rnd() * 3)),
    bcc: take(Math.floor(rnd() * 2)),
    attachments: [...Array(Math.floor(rnd() * 4))].map(() => file(pick(fileNames), rnd() < 0.2)),
    ringId: null,
  };
  const bound = rnd() < 0.2 ? null : pick(rings);
  const exceptions = rnd() < 0.3 ? [{ a: "abccorp.vn", b: "abccorp.com" }] : [];
  const scenario = { now: NOW, rings, ringId: bound?.id ?? null, snapshot, exceptions };
  scenario.outsiders =
    bound === null
      ? null
      : match
          .findOutsiders(bound, snapshot)
          .map((o) => ({ field: o.field, address: o.entry.address, reason: o.reason }));
  scenario.attachments =
    bound === null
      ? null
      : att.checkAttachments(bound, rings, snapshot.attachments, now).map((c) => ({
          name: c.attachment.name,
          status: c.status,
          foreignRingIds: c.foreignRingIds,
        }));
  scenario.lookalikes = look
    .findLookalikes({ ring: bound, rings, snapshot, exceptions, now })
    .map((x) => ({
      field: x.field,
      address: x.entry.address,
      domain: x.domain,
      reference: x.reference.domain,
      source: x.reference.source,
      ringId: x.reference.ringId,
      rule: x.rule,
    }));
  scenario.suggested = suggestRing(rings, snapshot);
  cases.scenarios.push(scenario);
}

const out = resolve(here, "../../tests/SecureMailRing.Core.Tests/Fixtures/parity.json");
mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, JSON.stringify(cases, null, 1) + "\n");
stdout.write(
  Object.entries(cases)
    .map(([k, v]) => `${k}: ${v.length}`)
    .join(", ") + "\n",
);
