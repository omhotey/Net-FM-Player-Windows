'use strict';
const assert=require('assert'),fs=require('fs'),vm=require('vm');
class Element{
  constructor(){this.hidden=false;this.children=[];this.events={};this.attributes={};this.className='';this.textContent='';this.classList={flags:{},remove(k){delete this.flags[k]},toggle(k,v){this.flags[k]=!!v}};}
  append(...items){this.children.push(...items)} replaceChildren(){this.children=[]} setAttribute(k,v){this.attributes[k]=v}
  addEventListener(name,fn){this.events[name]=fn} focus(){} querySelector(tag){return this.children.find(x=>tag==='button'&&x.type==='button')}
}
const nodes={};for(const id of ['menu','messages-option','about-option','notices-panel','notices-close','notices-list','notices-new','notices-read'])nodes[id]=new Element();nodes['notices-panel'].hidden=true;
const document={getElementById:id=>nodes[id],createElement:()=>new Element(),addEventListener(){}};
const now=Date.now(),iso=offset=>new Date(now+offset).toISOString().replace(/\.\d{3}Z$/,'Z');
const row=(id,pinned=false,stations=[])=>({id,version:1,title:'Сообщение '+id,summary:'Кратко',body:'Текст',link_url:'https://example.org/',link_label:'Открыть',pinned,starts_at:iso(-60000),ends_at:iso(60000),stations});
const data={schema_version:1,generated_at:iso(0),messages:[row('1'),row('2',true,['upwaveradio'])]};
const saved={'netfm.notices.cache.v1':JSON.stringify(data)},storage={getItem:k=>saved[k]||null,setItem:(k,v)=>saved[k]=v};
const context={window:{},URL,TextDecoder,Uint8Array,Date,JSON,Number,Array,Set,Error,AbortController,fetch:async()=>{throw new Error('offline')},setTimeout:()=>1,clearTimeout(){},setInterval(){}};
vm.createContext(context);vm.runInContext(fs.readFileSync('web-vinyl/notices.js','utf8'),context);
const api=context.window.NetFmNotices,actions=[],notices=api.create({document,storage,send:x=>actions.push(x)});
const menu=nodes['menu'],option=nodes['messages-option'],about=nodes['about-option'];
assert.strictEqual(menu.classList.flags['has-notices'],true,'unread badge on menu');assert.strictEqual(option.classList.flags['has-notices'],true,'unread badge on menu item');
notices.setStation('upwaveradio');assert(menu.attributes['aria-label'].includes('2'),'accessible count');
notices.open();assert.strictEqual(nodes['notices-panel'].hidden,false,'opens via menu');
let cards=nodes['notices-list'].children;assert.strictEqual(cards.length,2);const pinned=cards[0];pinned.children[0].events.click();assert.strictEqual(pinned.children[1].hidden,false);assert(menu.attributes['aria-label'].includes('1'));assert(saved['netfm.notices.read.v1'].includes('2:1'));
cards[1].children[0].events.click();assert.strictEqual(menu.classList.flags['has-notices'],false,'read pin does not indicate unread');assert.strictEqual(option.classList.flags['has-notices'],false);assert.strictEqual(nodes['notices-new'].attributes['aria-pressed'],'true');
notices.setStation('other');nodes['notices-read'].events.click();assert.strictEqual(nodes['notices-list'].children.length,1,'read message in archive');nodes['notices-new'].events.click();
notices.setUpdate({state:'available',urlAvailable:true});assert.strictEqual(menu.classList.flags['has-notices'],true,'update visible');assert.strictEqual(option.classList.flags['has-notices'],false,'update alone is not an unread message');assert.strictEqual(about.classList.flags['has-update'],true,'update indicated at about');cards=nodes['notices-list'].children;cards[0].children[0].events.click();cards[0].children[1].children[1].events.click();assert.strictEqual(actions[0].action,'open-update');
notices.setUpdate({state:'current'});assert.strictEqual(menu.classList.flags['has-notices'],false);assert.strictEqual(about.classList.flags['has-update'],false);notices.syncBadge();assert.strictEqual(option.classList.flags['has-notices'],false,'rebuilt option synced');
const nextFeed={...data,messages:[{...row('2',true,['upwaveradio']),version:2}]};saved['netfm.notices.cache.v1']=JSON.stringify(nextFeed);const next=api.create({document,storage,send:x=>actions.push(x)});next.setStation('other');assert.strictEqual(menu.classList.flags['has-notices'],false,'other station excludes targeted update');next.setStation('upwaveradio');assert.strictEqual(menu.classList.flags['has-notices'],true,'new version is unread');assert.strictEqual(option.classList.flags['has-notices'],true);next.setUpdate({state:'available',urlAvailable:true});assert(menu.attributes['aria-label'].includes('обновление'));assert.strictEqual(option.classList.flags['has-notices'],true,'unread and update');assert.strictEqual(about.classList.flags['has-update'],true,'both items indicated');next.setUpdate({state:'current'});next.open();nodes['notices-list'].children[0].children[0].events.click();assert.strictEqual(menu.classList.flags['has-notices'],false,'new version becomes read');next.setStation('other');next.setStation('upwaveradio');assert.strictEqual(menu.classList.flags['has-notices'],false,'read state shared across station changes');
const mixed=api.parseFeed({schema_version:1,messages:[{...row('8'),title:''},row('9')]});assert.strictEqual(mixed.length,1,'bad message must not hide valid messages');assert.strictEqual(mixed[0].id,'9');assert.throws(()=>api.parseFeed({schema_version:1,messages:[{...row('8'),title:''}]}),'all-invalid feed keeps cached messages');assert.strictEqual(api.parseFeed({schema_version:1,messages:[]}).length,0,'valid empty feed clears cache');
assert.throws(()=>api.parseFeed({schema_version:2,messages:[]}));assert.throws(()=>api.parseFeed({schema_version:1,messages:[{...row('3'),ends_at:'invalid'}]}));
const expired=api.parseFeed({schema_version:1,messages:[{...row('4'),ends_at:iso(-1000)}]});assert(expired[0].end<now);
const unsafe=api.parseFeed({schema_version:1,messages:[{...row('5'),link_url:'javascript:alert(1)'}]});assert.strictEqual(unsafe[0].url,'');

const rich=api.parseFeed({schema_version:1,messages:[{...row('6'),body_html:'<p>Привет</p>',image_url:'https://example.org/a.png'}]});assert.strictEqual(rich[0].html,'<p>Привет</p>');assert.strictEqual(rich[0].image,'https://example.org/a.png');
const badImage=api.parseFeed({schema_version:1,messages:[{...row('7'),image_url:'javascript:alert(1)'}]});assert.strictEqual(badImage[0].image,'');
(async()=>{const bytes=new TextEncoder().encode('я'.repeat(200000));let done=false;const response={headers:{get:()=>null},body:{getReader:()=>({read:async()=>done?{done:true}:(done=true,{done:false,value:bytes}),releaseLock(){}})}};assert.strictEqual((await api.limitedText(response)).length,200000);console.log('PASS: offline cache, tabs, unread, pin, stations, update, expiry, links, rich fields and large feed');})().catch(e=>{console.error(e);process.exitCode=1});
