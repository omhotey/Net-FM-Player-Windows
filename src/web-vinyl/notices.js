'use strict';
(function(global){
  const endpoint='https://net-fm.ru/wp-json/net-fm-player/v1/messages', maxBytes=16777216;
  const readKey='netfm.notices.read.v1', cacheKey='netfm.notices.cache.v1';
  function utc(value){if(typeof value!=='string'||!/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$/.test(value))return NaN;const time=Date.parse(value);return Number.isFinite(time)&&new Date(time).toISOString().replace('.000Z','Z')===value?time:NaN;}
  function lengthAtMost(text,max){return typeof text==='string'&&Array.from(text).length<=max;}
  function safeUrl(value){if(typeof value!=='string'||value.length>2048)return '';try{const u=new URL(value);return u.protocol==='https:'&&!u.username&&!u.password?u.href:'';}catch{return '';}}
  function parseFeed(value){
    if(!value||value.schema_version!==1||!Array.isArray(value.messages)||value.messages.length>50)throw new Error('Invalid messages');
    const accepted=[];for(const item of value.messages){try {
      if(!item||typeof item.id!=='string'||!/^\d{1,20}$/.test(item.id)||!Number.isSafeInteger(item.version)||item.version<1||!lengthAtMost(item.title,160)||!item.title.trim()||!lengthAtMost(item.summary,300)||!lengthAtMost(item.body,5000)||!lengthAtMost(item.link_label,80)||typeof item.pinned!=='boolean'||!Array.isArray(item.stations)||item.stations.length>50||item.stations.some(s=>typeof s!=='string'||! /^[a-z0-9_-]{1,128}$/i.test(s)))throw new Error('Invalid message');
      const start=utc(item.starts_at),end=item.ends_at===null?null:utc(item.ends_at);
      if(!Number.isFinite(start)||(end!==null&&(!Number.isFinite(end)||end<=start)))throw new Error('Invalid dates');
      let url='';if(item.link_url){try{const u=new URL(item.link_url);if(u.protocol==='https:'&&!u.username&&!u.password)url=u.href;}catch{}}
      const html=typeof item.body_html==='string'&&item.body_html.length<=120000?item.body_html:'';const image=safeUrl(item.image_url);
      accepted.push({id:item.id,version:item.version,title:item.title,summary:item.summary,body:item.body,html,image,pinned:item.pinned,stations:item.stations,start,end,url,label:item.link_label});
    }catch{}}
    if(value.messages.length && !accepted.length)throw new Error('No valid messages');
    return accepted;
  }
  async function limitedText(response){
    const length=Number(response.headers.get('content-length'));if(Number.isFinite(length)&&length>maxBytes)throw new Error('Too large');
    if(!response.body||!response.body.getReader)throw new Error('Streaming unavailable');
    const reader=response.body.getReader(), chunks=[];let total=0;
    try {while(true){const {done,value}=await reader.read();if(done)break;total+=value.byteLength;if(total>maxBytes)throw new Error('Too large');chunks.push(value);}}
    finally {reader.releaseLock();}
    const result=new Uint8Array(total);let offset=0;for(const chunk of chunks){result.set(chunk,offset);offset+=chunk.byteLength;}return new TextDecoder('utf-8',{fatal:true}).decode(result);
  }
  function create(options){
    const {document,send,storage}=options,find=id=>document.getElementById(id);
    const panel=find('notices-panel'),close=find('notices-close'),list=find('notices-list'),newTab=find('notices-new'),readTab=find('notices-read');
    let feed=[],station='',update=null,loading=false,rendered='',expanded=new Set(),opened=new Set(),read={},view='new';
    try {const saved=JSON.parse(storage.getItem(readKey)||'{}');if(saved&&typeof saved==='object'&&!Array.isArray(saved))read=saved;}catch{}
    try {const cached=JSON.parse(storage.getItem(cacheKey)||'null');if(cached)feed=parseFeed(cached);}catch{}
    const key=item=>item.id+':'+item.version;
    function active(){const now=Date.now();return feed.filter(item=>item.start<=now&&(item.end===null||now<item.end)&&(!item.stations.length||item.stations.includes(station)));}
    function visibleCount(items){const unread=items.filter(item=>!read[key(item)]).length;return {unread,show:items.length>0||!!update};}
    function updateBadge(){const info=visibleCount(active()),hasUnread=info.unread>0;const menu=find('menu'),option=find('messages-option'),about=find('about-option');if(menu){menu.classList.toggle('has-notices',hasUnread||!!update);menu.setAttribute('aria-label',hasUnread?'Меню, непрочитанных сообщений: '+info.unread+(update?', доступно обновление':''):(update?'Меню, доступно обновление':'Меню'));}if(option){option.classList.toggle('has-notices',hasUnread);option.setAttribute('aria-label',hasUnread?'Сообщения, непрочитанных: '+info.unread:'Сообщения');}if(about){about.classList.toggle('has-update',!!update);about.setAttribute('aria-label',update?'О приложении, доступно обновление':'О приложении');}}
    function saveRead(item){read[key(item)]=true;const keys=Object.keys(read);if(keys.length>500)for(const k of keys.slice(0,keys.length-500))delete read[k];try{storage.setItem(readKey,JSON.stringify(read));}catch{}updateBadge();}
    function button(label,handler){const b=document.createElement('button');b.type='button';b.className='notice-card__action';b.textContent=label;b.addEventListener('click',handler);return b;}
    function richBody(container,html){
      if(!html||typeof DOMParser!=='function')return false;
      const doc=new DOMParser().parseFromString(html,'text/html'),allowed=['p','br','strong','b','em','i','ul','ol','li','a','img'];
      function copy(node,dest){
        if(node.nodeType===3){dest.append(document.createTextNode(node.nodeValue));return;}if(node.nodeType!==1)return;
        const tag=node.tagName.toLowerCase();if(!allowed.includes(tag))return;const el=document.createElement(tag);
        if(tag==='a'){const href=safeUrl(node.getAttribute('href')||'');if(!href){for(const c of node.childNodes)copy(c,dest);return;}el.href=href;el.addEventListener('click',e=>{e.preventDefault();send({action:'open-notice-url',url:href});});}
        if(tag==='img'){const src=safeUrl(node.getAttribute('src')||'');if(!src)return;el.src=src;el.alt=(node.getAttribute('alt')||'').slice(0,300);el.loading='lazy';el.referrerPolicy='no-referrer';}
        for(const c of node.childNodes)copy(c,el);dest.append(el);
      }
      for(const node of doc.body.childNodes)copy(node,container);return container.childNodes.length>0;
    }
    function card(item,isUpdate){
      const id=isUpdate?'update':key(item),article=document.createElement('article');article.className='notice-card'+(!isUpdate&&!read[id]?' is-unread':'');
      const head=document.createElement('button');head.type='button';head.className='notice-card__head';head.setAttribute('aria-expanded',String(expanded.has(id)));
      const text=document.createElement('span');text.className='notice-card__text';
      const title=document.createElement('span');title.className='notice-card__title';title.textContent=item.title;text.append(title);
      if(item.pinned&&!isUpdate){const pin=document.createElement('span');pin.className='notice-card__pin';pin.setAttribute('aria-label','Закреплено');pin.setAttribute('title','Закреплено');title.append(pin);}
      if(item.summary){const summary=document.createElement('span');summary.className='notice-card__summary';summary.textContent=item.summary;text.append(summary);}
      const arrow=document.createElement('span');arrow.className='notice-card__arrow';arrow.setAttribute('aria-hidden','true');arrow.textContent='';head.append(text,arrow);
      const body=document.createElement('div');body.className='notice-card__body';body.hidden=!expanded.has(id);const content=document.createElement('div');if(isUpdate||!richBody(content,item.html))content.textContent=item.body;body.append(content);if(!isUpdate&&item.image){const img=document.createElement('img');img.src=item.image;img.alt='';img.loading='lazy';img.referrerPolicy='no-referrer';body.append(img);}
      if(isUpdate)body.append(button(update.busy?update.label:'Обновить',()=>send({action:'open-update'})));
      else if(item.url)body.append(button(item.label||'Открыть',()=>send({action:'open-notice-url',url:item.url})));
      if(isUpdate&&update.busy)body.querySelector('button').disabled=true;
      head.addEventListener('click',()=>{const open=!expanded.has(id);if(open){expanded.add(id);opened.add(id);}else expanded.delete(id);body.hidden=!open;head.setAttribute('aria-expanded',String(open));if(open&&!isUpdate&&!read[id]){saveRead(item);article.classList.remove('is-unread');}});
      article.append(head,body);return article;
    }
    function render(){
      const items=active().filter(item=>view==='read'?(!item.pinned&&!!read[key(item)]):(item.pinned||!read[key(item)]||opened.has(key(item)))).sort((a,b)=>Number(b.pinned)-Number(a.pinned));
      newTab.setAttribute('aria-pressed',String(view==='new'));readTab.setAttribute('aria-pressed',String(view==='read'));
      updateBadge();const token=JSON.stringify([items,update,view]);if(token===rendered)return;rendered=token;list.replaceChildren();
      if(update&&view==='new')list.append(card({title:'Доступно обновление',summary:'Новая версия NET FM для Windows',body:'Обновите плеер, чтобы получить новые возможности.'},true));
      for(const item of items)list.append(card(item,false));
      if((!update||view==='read')&&!items.length){const p=document.createElement('p');p.className='notices-empty';p.textContent=view==='read'?'Пока нет прочитанных сообщений':'Новых сообщений нет';list.append(p);}
    }
    function closePanel(){panel.hidden=true;expanded.clear();opened.clear();rendered='';render();const target=find('menu');if(target&&!target.hidden)target.focus();}
    function selectView(next){view=next;expanded.clear();opened.clear();rendered='';render();}
    newTab.addEventListener('click',()=>selectView('new'));readTab.addEventListener('click',()=>selectView('read'));
    close.addEventListener('click',closePanel);document.addEventListener('keydown',e=>{if(e.key==='Escape'&&!panel.hidden){e.preventDefault();closePanel();}});
    async function refresh(){
      if(loading)return;loading=true;const controller=new AbortController(),timeout=setTimeout(()=>controller.abort(),8000);
      try {const response=await fetch(endpoint,{credentials:'omit',cache:'no-store',signal:controller.signal,redirect:'error'});if(!response.ok)throw new Error('Unavailable');const raw=await limitedText(response), data=JSON.parse(raw),next=parseFeed(data);feed=next;try{storage.setItem(cacheKey,raw);}catch{try{storage.removeItem(cacheKey);}catch{}}render();}catch{}finally{clearTimeout(timeout);loading=false;render();}
    }
    function setUpdate(data){const available=data.state==='available'&&data.urlAvailable;const busy=data.state==='downloading'||data.state==='installing';if(available)update={busy:false,label:'Обновить'};else if(busy&&update){update.busy=true;update.label=data.state==='installing'?'Установка обновления':'Загрузка обновления';}else if(!busy)update=null;render();}
    render();refresh();setInterval(()=>{refresh();render();},300000);setInterval(render,60000);
    return {open(){if(panel.hidden){view='new';panel.hidden=false;render();close.focus();refresh();}},syncBadge:updateBadge,setStation(value){station=typeof value==='string'?value:'';render();},setUpdate,refresh};
  }
  global.NetFmNotices={create,parseFeed,limitedText};
})(window);
