const fs=require('fs'),assert=require('assert');
const source=fs.readFileSync('web-vinyl/host.js','utf8');
const start=source.indexOf('let aboutReturnFocus='),end=source.indexOf("$('update-badge').addEventListener",start);
assert(start>=0&&end>start);
let handler, active;
const document={get activeElement(){return active;},addEventListener(name,fn){if(name==='keydown')handler=fn;}};
function control(){return {isConnected:true,focus(){active=this;},getClientRects(){return [1]},addEventListener(){}};}
const close=control(),site=control(),donate=control(),update=control(),menu=control(),badge=control();
const overlay={hidden:true,addEventListener(){},querySelectorAll(){return [close,site,donate,update].filter(e=>!e.disabled);}};
const els={'about-overlay':overlay,'about-close':close,menu};
const list={hidden:false,contains(el){return el===station;}};const station=control();menu.setAttribute=()=>{};
const api=Function('$','document','list',source.slice(start,end)+';return {showAbout,hideAbout};')(id=>els[id],document,list);
function key(key,shiftKey=false){const e={key,shiftKey,preventDefault(){this.prevented=true;}};handler(e);return e;}
active=badge;api.showAbout();assert.strictEqual(active,close);assert(!overlay.hidden);
assert(key('Tab',true).prevented);assert.strictEqual(active,update);
assert(key('Tab').prevented);assert.strictEqual(active,close);
active=site;assert(!key('Tab').prevented);
key('Escape');assert(overlay.hidden);assert.strictEqual(active,badge);
active=station;api.showAbout();key('Escape');assert.strictEqual(active,menu);
active=badge;api.showAbout();update.disabled=true;assert(key('Tab',true).prevented);assert.strictEqual(active,donate);
console.log('PASS: dialog keyboard focus, disabled controls and return focus');
