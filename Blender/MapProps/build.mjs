// 맵 소품을 한꺼번에 만든다: *.sculta → Assets/Resources/MapProps/*.glb
//   node Blender/MapProps/build.mjs [이름 ...] [--render 폴더]     (이름을 빼면 전부)
import { spawnSync } from 'node:child_process';
import { readdirSync, mkdirSync } from 'node:fs';
import { homedir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const tool = join(homedir(), 'tools/sculta/node_modules/sculta-3d/bin/sculta.mjs');
const out = resolve(here, '../../Assets/Resources/MapProps');
mkdirSync(out, { recursive: true });

let names = process.argv.slice(2), pictures = null;
const at = names.indexOf('--render');
if (at >= 0) { pictures = names[at + 1]; names.splice(at, 2); }
if (names.length === 0) names = readdirSync(here).filter(f => f.endsWith('.sculta')).map(f => f.slice(0, -7));

let failed = 0;
for (const name of names) {
  const args = [tool, 'eval', '--strict', '--scene', '--smooth', '35', '--out', join(out, name + '.glb')];
  if (pictures) args.push('--render', join(pictures, name + '.png'), '--view', 'iso', '--size', '400');
  const r = spawnSync(process.execPath, [...args, join(here, name + '.sculta')], { encoding: 'utf8' });
  const text = (r.stdout || '') + (r.stderr || '');
  const bad = r.status !== 0 || /WT=(?!ok)|NM=[1-9]/.test(text);
  if (bad) failed++;
  const tris = [...text.matchAll(/ F=(\d+)/g)].reduce((s, m) => s + +m[1], 0);
  console.log(`${bad ? '실패' : '완료'} ${name}  F=${tris}`);
  for (const line of text.split('\n')) if (line.startsWith('WARN')) console.log('  ' + line);
  if (bad) console.log(text.split('\n').slice(0, 12).join('\n'));
}
process.exit(failed ? 1 : 0);
