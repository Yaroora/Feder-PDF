/* Mac-only compatibility prelude. Loaded before PDF.js in page and worker. */
(() => {
  'use strict';
  const define = (obj, key, value) => { if (typeof obj[key] !== 'function') Object.defineProperty(obj,key,{value,writable:true,configurable:true}); };
  for (const Proto of [Map.prototype, WeakMap.prototype]) {
    define(Proto,'getOrInsert',function getOrInsert(key,value) { if (this.has(key)) return this.get(key); this.set(key,value); return value; });
    define(Proto,'getOrInsertComputed',function getOrInsertComputed(key,fn) { if (typeof fn !== 'function') throw new TypeError('Callback must be callable'); if (this.has(key)) return this.get(key); const value=fn(key); this.set(key,value); return value; });
  }
  define(Promise,'withResolvers',function withResolvers() { let resolve,reject;const promise=new this((a,b)=>{resolve=a;reject=b}); return {promise,resolve,reject}; });
  define(Promise,'try',function promiseTry(fn,...args) { return new this(resolve=>resolve(fn(...args))); });
  define(URL,'parse',function parse(url,base) { try { return new URL(url,base); } catch { return null; } });
  define(Uint8Array.prototype,'toHex',function toHex() { let s='';for(const value of this)s+=value.toString(16).padStart(2,'0');return s; });
  define(Uint8Array.prototype,'toBase64',function toBase64(options) {
    const {alphabet='base64',omitPadding=false}=options??{};
    if (!['base64','base64url'].includes(alphabet))throw new TypeError('Invalid alphabet');
    let raw='';for(let i=0;i<this.length;i+=16384)raw+=String.fromCharCode(...this.subarray(i,i+16384));
    let result=btoa(raw);if(alphabet==='base64url')result=result.replace(/\+/g,'-').replace(/\//g,'_');return omitPadding?result.replace(/=+$/,''):result;
  });
  define(Uint8Array,'fromBase64',function fromBase64(input,options) {
    if(typeof input!=='string')throw new TypeError('Expected string');
    const {alphabet='base64',lastChunkHandling='loose'}=options??{};
    if(!['base64','base64url'].includes(alphabet)||!['loose','strict','stop-before-partial'].includes(lastChunkHandling))throw new TypeError('Invalid options');
    let s=input.replace(/[\t\n\f\r ]/g,'');
    if(alphabet==='base64url'){if(/[^A-Za-z0-9_\-=]/.test(s))throw new SyntaxError('Invalid base64url');s=s.replace(/-/g,'+').replace(/_/g,'/');}
    if(/[^A-Za-z0-9+/=]/.test(s)||!/^[A-Za-z0-9+/]*={0,2}$/.test(s))throw new SyntaxError('Invalid base64');
    if(lastChunkHandling==='stop-before-partial'&&!s.includes('='))s=s.slice(0,s.length-s.length%4);
    if(s.includes('=')&&s.length%4!==0||lastChunkHandling==='strict'&&s.length%4!==0||s.length%4===1)throw new SyntaxError('Invalid padding');
    const raw=atob(s);const result=Uint8Array.from(raw,c=>c.charCodeAt(0));
    if(lastChunkHandling==='strict'&&result.toBase64()!==s)throw new SyntaxError('Noncanonical base64');
    return result;
  });
  define(ArrayBuffer.prototype,'transferToFixedLength',function transferToFixedLength(length=this.byteLength) {
    const n=Number(length);if(!Number.isSafeInteger(n)||n<0)throw new RangeError('Invalid buffer size');
    const result=new ArrayBuffer(n);new Uint8Array(result).set(new Uint8Array(this,0,Math.min(n,this.byteLength)));structuredClone(this,{transfer:[this]});return result;
  });
  // Exact finite IEEE-754 accumulation in units of 2^-1074, followed by
  // rounding to nearest-even. Unlike ordinary summation this preserves cancellation.
  define(Math,'sumPrecise',function sumPrecise(values) {
    let total=0n,positive=false,negative=false,nan=false,allNegZero=true;
    const bits=new DataView(new ArrayBuffer(8));const fractionMask=(1n<<52n)-1n;
    for(const value of values) {
      if(typeof value!=='number')throw new TypeError('Expected number');
      if(!Object.is(value,-0))allNegZero=false;
      if(Number.isNaN(value)){nan=true;continue;}if(value===Infinity){positive=true;continue;}if(value===-Infinity){negative=true;continue;}
      bits.setFloat64(0,value);const raw=bits.getBigUint64(0),exp=Number((raw>>52n)&2047n);
      let integer=raw&fractionMask;if(exp)integer=(integer|(1n<<52n))<<BigInt(exp-1);
      total+=(raw>>63n)?-integer:integer;
    }
    if(nan||positive&&negative)return NaN;if(positive)return Infinity;if(negative)return -Infinity;
    if(total===0n)return allNegZero?-0:0;
    const sign=total<0n?-1:1;let magnitude=total<0n?-total:total;
    const shift=Math.max(0,magnitude.toString(2).length-53);
    if(shift){const unit=1n<<BigInt(shift),half=unit>>1n,rem=magnitude&(unit-1n);magnitude>>=BigInt(shift);if(rem>half||rem===half&&(magnitude&1n))magnitude++;}
    return sign*Number(magnitude)*2**(shift-1074);
  });
})();
