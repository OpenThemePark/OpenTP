#!/usr/bin/env node
// Public REA MCP batch client. REA owns analysis, evidence and engine lifecycle.
import fs from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createRequire } from 'node:module';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const reaRoot = path.resolve(process.env.REA_ROOT || path.join(root, '../rea'));
const require = createRequire(path.join(reaRoot, 'package.json'));
const { Client } = require('@modelcontextprotocol/client');
const { StdioClientTransport } = require('@modelcontextprotocol/client/stdio');
const [planPath, outputPath] = process.argv.slice(2);
if (!planPath || !outputPath) throw new Error('Usage: node tools/rea/native-batch.mjs PLAN.json NEW_OUTPUT_DIRECTORY');
const output = path.resolve(outputPath);
await fs.mkdir(output); // Refuse existing output; never replace prior evidence.
const plan = JSON.parse(await fs.readFile(planPath, 'utf8'));
const client = new Client({name:'opentpi-native-research', version:'1.0.0'});
const transport = new StdioClientTransport({
  command: process.execPath,
  args: [path.join(reaRoot, 'scripts/rea.mjs'), 'mcp'],
  env: {...process.env,
    REA_GHIDRA_PROJECT_PATH: process.env.REA_GHIDRA_PROJECT_PATH || path.join(root, 'OpenTP.gpr'),
    REA_GHIDRA_PROGRAM_NAME: 'Game.exe',
    GHIDRA_HEADLESS_MAXMEM: process.env.GHIDRA_HEADLESS_MAXMEM || '2G'},
  stderr: 'inherit'
});
const evidence = new Map();
const manifest = [];
function resolve(value) {
  if (typeof value === 'string' && value.startsWith('$evidence:')) {
    const id = evidence.get(value.slice(10));
    if (!id) throw new Error(`Missing earlier Evidence reference: ${value}`);
    return id;
  }
  if (Array.isArray(value)) return value.map(resolve);
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k,v])=>[k,resolve(v)]));
  return value;
}
async function call(tool, args) {
  const result = await client.callTool({name:tool, arguments:args}, undefined, {timeout:240000});
  if (result.isError) throw new Error(`${tool}: ${JSON.stringify(result)}`);
  const content = result.structuredContent;
  if (!content) throw new Error(`${tool} omitted structuredContent; retain response and inspect before continuing`);
  return content;
}
try {
  await client.connect(transport);
  const available = new Set((await client.listTools()).tools.map(t=>t.name));
  for (const step of plan) {
    if (!/^[a-z0-9-]+$/.test(step.id) || !available.has(step.tool)) throw new Error(`Invalid or unavailable step ${step.id}/${step.tool}`);
  }
  const opened = await call('open_binary', {path:path.join(root,'OGData/Game.exe'), provider_id:'ghidra'});
  await fs.writeFile(path.join(output,'target.json'), JSON.stringify(opened,null,2));
  for (const step of plan) {
    const content = await call(step.tool, resolve(step.arguments));
    const file = path.join(output, step.id+'.json');
    await fs.writeFile(file, JSON.stringify(content,null,2), {flag:'wx'});
    const id = content.normalized_result?.parent_evidence_id || content.evidence_id;
    if (id) evidence.set(step.id,id);
    manifest.push({step:step.id, tool:step.tool, evidence_id:id ?? null, file});
    console.log(JSON.stringify(manifest.at(-1)));
  }
  const bundle = await call('export_evidence_bundle', {path:path.join(output,'evidence.json'), overwrite:false});
  // Read back the exact externally written target before reporting success.
  const bytes = await fs.readFile(path.join(output,'evidence.json'));
  JSON.parse(bytes.toString('utf8'));
  await fs.writeFile(path.join(output,'manifest.json'), JSON.stringify({target:opened,steps:manifest,bundle},null,2));
  console.log(JSON.stringify({export:bundle, verified_bytes:bytes.length}));
} finally {
  try { await client.callTool({name:'close_binary',arguments:{}},undefined,{timeout:30000}); }
  finally { await client.close(); }
}
