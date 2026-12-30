// Triangle reduction for hq_mesh.py with meshoptimizer 1.3.0 (MIT), WASM build from npm, kept in .tools/meshopt.
//   node hq_simplify.mjs <job.json>
// job: {lib, bin, out, verts, tris, locks, stride, weights, steps: [{from, count, target, error, flags, lock}]}; from and count in triangles.
// bin: float32 positions, float32 attributes, uint32 indices, then `locks` times uint8 per vertex (0 free, 2 seams stay).
import fs from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";

const job = JSON.parse(fs.readFileSync(process.argv[2], "utf8"));
const { MeshoptSimplifier: S } = await import(pathToFileURL(path.join(job.lib, "meshopt_simplifier.mjs")).href);
await S.ready;
S.useExperimentalFeatures = true;
const raw = fs.readFileSync(job.bin), b = raw.buffer.slice(raw.byteOffset, raw.byteOffset + raw.length);
const nv = job.verts, ns = job.stride;
let o = 0;
const pos = new Float32Array(b, o, nv * 3); o += nv * 12;
const att = new Float32Array(b, o, nv * ns); o += nv * ns * 4;
const idx = new Uint32Array(b, o, job.tris * 3); o += job.tris * 12;
const locks = [];
for (let i = 0; i < job.locks; i++) { locks.push(new Uint8Array(b, o, nv)); o += nv; }
const out = [], info = [];
for (const s of job.steps) {
  const part = idx.slice(s.from * 3, (s.from + s.count) * 3);
  const [r, e] = S.simplifyWithAttributes(part, pos, 3, att, ns, job.weights, locks[s.lock], Math.max(3, s.target * 3), s.error, s.flags);
  info.push({ tris: r.length / 3, error: e });
  out.push(Buffer.from(r.buffer, r.byteOffset, r.byteLength));
}
fs.writeFileSync(job.out, Buffer.concat(out));
console.log(JSON.stringify(info));
