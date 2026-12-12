'use strict';
const assert=require('assert'),fs=require('fs'),vm=require('vm');
const source=fs.readFileSync('web-vinyl/host.js','utf8');
const nodes=new Map(),timers=[];let handler;
class Node { constructor(){this.dataset={};this.style={setProperty(){}};this.classList={items:new Set(),toggle:(key,on)=>on?this.classList.items.add(key):this.classList.items.delete(key),add:key=>this.classList.items.add(key),remove:key=>this.classList.items.delete(key)};this.events={};this.hidden=true;this.children=[];this.clientWidth=100;this.scrollWidth=100;} addEventListener(n,f){this.events[n]=f;} setAttribute(){} removeAttribute(name){delete this[name];} replaceChildren(){this.children=[];} append(x){this.children.push(x);} querySelector(){return this;} getBoundingClientRect(){return {width:400,bottom:400,top:0};} }
const get=id=>{if(!nodes.has(id))nodes.set(id,new Node());return nodes.get(id);};
const doc={getElementById:get,querySelector:get,createElement:()=>new Node(),addEventListener(){},body:new Node(),documentElement:{clientWidth:1020,clientHeight:500,scrollWidth:1020,scrollHeight:500}};
const ctx={document:doc,window:{NetFmNotices:{create:()=>({setStation(){},setUpdate(){},syncBadge(){}})},localStorage:{},chrome:{webview:{postMessage(){},addEventListener(n,f){handler=f;}}},addEventListener(){}},matchMedia:()=>({matches:false}),makeTonearmClock:()=>()=>({progress:0,changed:false}),tonearmBounds:()=>({outer:0,inner:1}),performance:{now:()=>1},setInterval(){},setTimeout(fn,ms){timers.push({fn,ms});},requestAnimationFrame(){},ResizeObserver:class{observe(){}},innerHeight:500};
vm.createContext(ctx);vm.runInContext(source,ctx);
const state=(key)=>({id:'s',trackKey:key,stationArt:'',station:'S',title:'',artist:'',stations:[],streams:[],audibleState:false,playing:false,ready:true,volume:.5});
const msg=data=>handler({data});const flush=()=>{while(timers.length){timers.shift().fn();}};
msg(state('a'));msg({kind:'cover',id:'s',trackKey:'a',data:'cover-a'});assert.strictEqual(timers.at(-1).ms,320);flush();assert.strictEqual(get('track-art').src,'cover-a');get('track-art').events.load();assert.ok(get('track-art').classList.items.has('is-visible'));
msg(state('b'));assert.ok(!get('track-art').classList.items.has('is-visible'),'old art fades out');msg({kind:'cover',id:'s',trackKey:'b',data:'cover-b'});msg(state('c'));msg({kind:'cover',id:'s',trackKey:'c',data:'cover-c'});flush();assert.strictEqual(get('track-art').src,'cover-c','stale cover must not replace the new one');get('track-art').events.load();assert.ok(get('track-art').classList.items.has('is-visible'),'new art fades in');
msg({kind:'cover',id:'s',trackKey:'b',data:'late-b'});flush();assert.strictEqual(get('track-art').src,'cover-c','late event must be ignored');
const controls=state('c');controls.stations=[{Id:'s',Name:'Station'}];controls.streams=[{index:0,label:'128 kbps',active:true},{index:1,label:'320 kbps',active:false}];
msg(controls);const stationButton=get('station-list').children[0],qualityButton=get('quality').children[0];
msg({...controls,title:'Another track'});assert.strictEqual(get('station-list').children[0],stationButton,'unchanged station controls must retain focus');assert.strictEqual(get('quality').children[0],qualityButton,'unchanged quality controls must retain focus');
msg({...controls,streams:[{index:0,label:'128 kbps',active:false},{index:1,label:'320 kbps',active:true}]});assert.notStrictEqual(get('quality').children[0],qualityButton,'quality controls update when selection changes');
console.log('PASS: cover transitions and stale updates');
