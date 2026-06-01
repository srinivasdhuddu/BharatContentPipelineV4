// KAN-346 smoke — port of the TS verifier into one self-contained JS so we
// can validate the algorithm against the real KAN-362 fixture without an
// Angular build. If this passes, the TS modules at
// src/rcos-client/src/app/why/{blake2b,canonical-json,rsa-verify}.ts are
// algorithmically correct against C#.
import { readFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const MASK64 = (1n << 64n) - 1n;
const IV = [0x6A09E667F3BCC908n,0xBB67AE8584CAA73Bn,0x3C6EF372FE94F82Bn,0xA54FF53A5F1D36F1n,0x510E527FADE682D1n,0x9B05688C2B3E6C1Fn,0x1F83D9ABFB41BD6Bn,0x5BE0CD19137E2179n];
const SIGMA = [[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15],[14,10,4,8,9,15,13,6,1,12,0,2,11,7,5,3],[11,8,12,0,5,2,15,13,10,14,3,6,7,1,9,4],[7,9,3,1,13,12,11,14,2,6,5,10,4,0,15,8],[9,0,5,7,2,4,10,15,14,1,11,12,6,8,3,13],[2,12,6,10,0,11,8,3,4,13,7,5,15,14,1,9],[12,5,1,15,14,13,4,10,0,7,6,3,9,2,8,11],[13,11,7,14,12,1,3,9,5,0,15,4,8,6,2,10],[6,15,14,9,11,3,0,8,12,2,13,7,1,4,10,5],[10,2,8,4,7,6,1,5,15,11,9,14,3,12,13,0],[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15],[14,10,4,8,9,15,13,6,1,12,0,2,11,7,5,3]];
function rotr64(x,n){return (((x>>n)|(x<<(64n-n)))&MASK64);}
function G(v,a,b,c,d,x,y){v[a]=(v[a]+v[b]+x)&MASK64;v[d]=rotr64(v[d]^v[a],32n);v[c]=(v[c]+v[d])&MASK64;v[b]=rotr64(v[b]^v[c],24n);v[a]=(v[a]+v[b]+y)&MASK64;v[d]=rotr64(v[d]^v[a],16n);v[c]=(v[c]+v[d])&MASK64;v[b]=rotr64(v[b]^v[c],63n);}
function compress(h,block,blockOffset,t,finalBlock){
  const v=new Array(16);for(let i=0;i<8;i++){v[i]=h[i];v[i+8]=IV[i];}
  v[12]^=t; if(finalBlock) v[14]^=0xFFFFFFFFFFFFFFFFn;
  const m=new Array(16);
  for(let i=0;i<16;i++){const o=blockOffset+i*8;
    m[i]=BigInt(block[o])|(BigInt(block[o+1])<<8n)|(BigInt(block[o+2])<<16n)|(BigInt(block[o+3])<<24n)|(BigInt(block[o+4])<<32n)|(BigInt(block[o+5])<<40n)|(BigInt(block[o+6])<<48n)|(BigInt(block[o+7])<<56n);}
  for(let r=0;r<12;r++){const s=SIGMA[r];
    G(v,0,4,8,12,m[s[0]],m[s[1]]);G(v,1,5,9,13,m[s[2]],m[s[3]]);G(v,2,6,10,14,m[s[4]],m[s[5]]);G(v,3,7,11,15,m[s[6]],m[s[7]]);
    G(v,0,5,10,15,m[s[8]],m[s[9]]);G(v,1,6,11,12,m[s[10]],m[s[11]]);G(v,2,7,8,13,m[s[12]],m[s[13]]);G(v,3,4,9,14,m[s[14]],m[s[15]]);}
  for(let i=0;i<8;i++) h[i]^=v[i]^v[i+8];
}
function blake2b(data,digestBytes=32){
  const h=IV.slice(); h[0]^=0x01010000n^BigInt(digestBytes);
  let tCounter=0n,offset=0;
  while(data.length-offset>128){tCounter+=128n;compress(h,data,offset,tCounter,false);offset+=128;}
  const remaining=data.length-offset; const fb=new Uint8Array(128);
  if(remaining>0) fb.set(data.subarray(offset,offset+remaining));
  tCounter+=BigInt(remaining); compress(h,fb,0,tCounter,true);
  const out=new Uint8Array(digestBytes);
  for(let i=0;i<digestBytes;i++) out[i]=Number((h[(i/8)|0]>>BigInt(8*(i%8)))&0xFFn);
  return out;
}
function toHexUpper(b){let s="";for(let i=0;i<b.length;i++)s+=b[i].toString(16).padStart(2,"0").toUpperCase();return s;}

const EXTRA=new Set([0x3C,0x3E,0x26,0x27,0x2B,0x60]);
function escapeChar(c){return "\\u"+c.toString(16).padStart(4,"0").toUpperCase();}
function writeString(s,out){
  out.push('"');
  for(let i=0;i<s.length;i++){const c=s.charCodeAt(i);
    if(c===0x22){out.push('\\"');continue;}
    if(c===0x5C){out.push("\\\\");continue;}
    if(c<0x20){
      if(c===0x08)out.push("\\b");else if(c===0x09)out.push("\\t");else if(c===0x0A)out.push("\\n");
      else if(c===0x0C)out.push("\\f");else if(c===0x0D)out.push("\\r");else out.push(escapeChar(c));
      continue;
    }
    if(c>0x7E||EXTRA.has(c)){out.push(escapeChar(c));continue;}
    out.push(s[i]);
  }
  out.push('"');
}
function writeValue(v,out){
  if(v===null){out.push("null");return;}
  if(typeof v==="string"){writeString(v,out);return;}
  if(typeof v==="number"){if(Number.isInteger(v)){out.push(v.toString(10));return;} out.push(v.toString());return;}
  if(typeof v==="bigint"){out.push(v.toString(10));return;}
  if(typeof v==="boolean"){out.push(v?"true":"false");return;}
  if(Array.isArray(v)){out.push("[");for(let i=0;i<v.length;i++){if(i>0)out.push(",");writeValue(v[i],out);}out.push("]");return;}
  if(typeof v==="object"){out.push("{");let first=true;for(const k of Object.keys(v)){if(!first)out.push(",");first=false;writeString(k,out);out.push(":");writeValue(v[k],out);}out.push("}");return;}
  throw new TypeError("unsupported");
}
function canonicalJsonBytes(v){const p=[];writeValue(v,p);return new TextEncoder().encode(p.join(""));}

function bytesToBigIntBE(b){let n=0n;for(let i=0;i<b.length;i++)n=(n<<8n)|BigInt(b[i]);return n;}
function modPow(base,exp,mod){if(mod===1n)return 0n;let r=1n;let bb=base%mod;let e=exp;while(e>0n){if(e&1n)r=(r*bb)%mod;e>>=1n;bb=(bb*bb)%mod;}return r;}

function rebuild(r){return{
  schema:r.schema,jobId:r.jobId,planId:r.planId,sceneId:r.sceneId,styleProfileName:r.styleProfileName,
  seed:r.seed,beatCount:r.beatCount,shotCount:r.shotCount,totalDurationSeconds:r.totalDurationSeconds,
  compiledAtUtcIso:r.compiledAtUtcIso,durationMs:r.durationMs,
  passes:r.passes.map(p=>({passName:p.passName,order:p.order,inputCount:p.inputCount,outputCount:p.outputCount,outputDigestBlake2bHex:p.outputDigestBlake2bHex,reason:p.reason})),
  contentHashBlake2b:"",signatureHex:""};}

const here=dirname(fileURLToPath(import.meta.url));
const path=join(here,"..","..","samples","kan-362","receipts","scene-001.receipt.json");
const receipt=JSON.parse(readFileSync(path,"utf8"));
const bytes=canonicalJsonBytes(rebuild(receipt));
const digest=blake2b(bytes,32);
const recomputed=toHexUpper(digest);
const exp=bytesToBigIntBE(digest)%3233n;
const sig=BigInt("0x"+receipt.signatureHex);
const rec=modPow(sig,17n,3233n);
console.log("canonicalJsonLen:",bytes.length);
console.log("canonicalJson:",new TextDecoder().decode(bytes).slice(0,200),"...");
console.log("receiptHash :",receipt.contentHashBlake2b);
console.log("recomputed  :",recomputed);
console.log("hashMatch   :",recomputed.toUpperCase()===receipt.contentHashBlake2b.toUpperCase());
console.log("expectedMsg :",exp.toString());
console.log("recoveredMsg:",rec.toString());
console.log("verified    :",rec===exp);
process.exit(rec===exp?0:1);
