import {createRequire} from 'node:module';
import fs from 'node:fs/promises';
const require=createRequire('/home/bazzite/Documents/repos/rea/package.json');
const {Client}=require('@modelcontextprotocol/client');
const {StdioClientTransport}=require('@modelcontextprotocol/client/stdio');
const client=new Client({name:'token55-discovery',version:'1'});
try {
 await client.connect(new StdioClientTransport({command:process.execPath,args:['/home/bazzite/Documents/repos/rea/scripts/rea.mjs','mcp'],env:{...process.env},stderr:'inherit'}));
 const tools=await client.listTools();
 const names=['open_binary','analyze_function','read_bytes','export_evidence_bundle','close_binary'];
 const selected=tools.tools.filter(t=>names.includes(t.name));
 if(selected.length!==names.length) throw Error('missing required tools');
 await fs.writeFile('tools/rea/token55-slice-20261215-0701-tools.json',JSON.stringify(selected,null,2),{flag:'wx'});
 console.log(JSON.stringify(selected.map(t=>({name:t.name,inputSchema:t.inputSchema}))));
} finally {await client.close();}
