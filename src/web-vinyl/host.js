'use strict';
const $ = id => document.getElementById(id), root=$('player'), list=$('station-list');
const send = message => window.chrome.webview.postMessage(message);
let state = null, stationReady=false, trackReady=false, shownTrack='', coverRevision=0;
// Character reveal adapted from NET FM Player 0.3.2, GPL-2.0-or-later.
let metadataVersion=0, metadataText='';
function showMetadata(title,artist){
  const key=JSON.stringify([title,artist]); if(key===metadataText)return; metadataText=key;
  const version=++metadataVersion, reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
  $('metadata-accessible').textContent=[title,artist].filter(Boolean).join(' — ');
  const alphabet='АБВГДЕЖЗИЙКЛМНОПРСТУФХЦЧШЩЭЮЯABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789';
  function reveal(element,value,offset){
    element.replaceChildren(); if(reduced){element.textContent=value;return;}
    Array.from(value).forEach((character,index)=>{
      const span=document.createElement('span');span.className='nfp__metadata-char';
      span.style.setProperty('--nfp-char-duration',(260+Math.random()*260)+'ms');
      span.textContent=character===' '?'\u00a0':alphabet[Math.floor(Math.random()*alphabet.length)];element.append(span);
      setTimeout(()=>{if(version!==metadataVersion)return;span.classList.add('is-fading');setTimeout(()=>{if(version!==metadataVersion)return;span.textContent=character===' '?'\u00a0':character;span.classList.remove('is-fading');span.classList.add('is-revealing');measureTitle();},130);},offset+index*48+Math.random()*90);
    });
  }
  reveal($('title'),title,0);reveal($('artist'),artist,90);measureTitle();
}
function renderCover(){ $('cover').className='nfp__cover'+(trackReady?'':stationReady?' is-fallback-art':' is-placeholder'); $('track-art').classList.toggle('is-visible',trackReady); }
const tonearmClock=makeTonearmClock();
let tonearmSceneWidth=0, cachedTonearmBounds=null;
function renderTonearm(){if(!state)return;const result=tonearmClock(state,performance.now()),scene=document.querySelector('.nfp__vinyl-media').getBoundingClientRect().width;if(!scene)return;if(scene!==tonearmSceneWidth || !cachedTonearmBounds){tonearmSceneWidth=scene;cachedTonearmBounds=tonearmBounds(scene);}const bounds=cachedTonearmBounds,angle=bounds.outer+(bounds.inner-bounds.outer)*result.progress;if(result.changed){root.classList.add('is-track-changing');setTimeout(()=>root.classList.remove('is-track-changing'),600);}root.style.setProperty('--nfp-tonearm-angle',angle.toFixed(3)+'deg');}
setInterval(renderTonearm,250);
// Title overflow measurement adapted from NET FM Player 0.3.2 (GPL-2.0-or-later).
let titleMeasurePending=false;
function measureTitle(){if(titleMeasurePending)return;titleMeasurePending=true;requestAnimationFrame(()=>{titleMeasurePending=false;const w=document.querySelector('.nfp__title-window'),t=$('title');const distance=Math.max(0,Math.ceil(t.scrollWidth-w.clientWidth));w.style.setProperty('--nfp-title-distance',distance+'px');w.style.setProperty('--nfp-title-duration',Math.max(5,distance/28+3)+'s');w.classList.toggle('is-overflowing',distance>1);});}
new ResizeObserver(measureTitle).observe(document.querySelector('.nfp__title-window'));
$('play').addEventListener('click',()=>send({action:'toggle'}));
$('compact').addEventListener('click',()=>send({action:'compact'}));
$('minimize').addEventListener('click',()=>send({action:'minimize'}));
$('hide').addEventListener('click',()=>send({action:'hide'}));
$('drag-bar').addEventListener('pointerdown',e=>{if(e.button===0&&!e.target.closest('button'))send({action:'drag'});});
$('volume').addEventListener('input',e=>send({action:'volume',value:Number(e.target.value)}));
document.querySelector('.nfp__volume').addEventListener('wheel',e=>{if(!e.deltaY)return;e.preventDefault();send({action:'volume-step',value:e.deltaY<0?1:-1});},{passive:false});
$('mute').addEventListener('click',()=>send({action:'mute'}));
function fitStationMenu(){if(list.hidden)return;list.classList.remove('is-above');const anchor=$('menu').getBoundingClientRect(), bounds=root.getBoundingClientRect(), bottom=Math.min(innerHeight,bounds.bottom), top=Math.max(0,bounds.top);let space=bottom-anchor.bottom-8;const above=anchor.top-top-8;if(space<120&&above>space){list.classList.add('is-above');space=above;}root.style.setProperty('--nfp-menu-max-height',Math.max(0,Math.floor(space))+'px');}
function reportLayout(){if(!state||!state.verifyLayout)return;requestAnimationFrame(()=>requestAnimationFrame(()=>{const rect=e=>{let r=e.getBoundingClientRect();return {left:r.left,top:r.top,right:r.right,bottom:r.bottom}};send({action:'layout-metrics',data:{compact:state.compact,open:!list.hidden,viewport:{width:document.documentElement.clientWidth,height:document.documentElement.clientHeight,scrollWidth:document.documentElement.scrollWidth,scrollHeight:document.documentElement.scrollHeight},root:rect(root),menu:list.hidden?null:rect(list),menuClientHeight:list.clientHeight,menuScrollHeight:list.scrollHeight,stations:list.children.length,head:rect(document.querySelector('.nfp__head')),vinyl:rect(document.querySelector('.nfp__vinyl-media')),info:rect(document.querySelector('.nfp__info')),panel:rect(document.querySelector('.nfp__panel')),volume:rect(document.querySelector('.nfp__volume'))}});}));}
$('menu').addEventListener('click',()=>{list.hidden=!list.hidden;$('menu').setAttribute('aria-expanded',String(!list.hidden));fitStationMenu();reportLayout();});
window.addEventListener('resize',()=>{fitStationMenu();reportLayout();});
document.addEventListener('pointerdown',e=>{if(!e.target.closest('.nfp__station-menu')){list.hidden=true;$('menu').setAttribute('aria-expanded','false');}if(!e.target.closest('#copy-menu'))$('copy-menu').hidden=true;});
document.querySelector('.nfp__track').addEventListener('contextmenu',e=>{e.preventDefault();if(!state||!state.trackKey)return;$('copy-menu').hidden=false;$('copy-track').focus();});
$('copy-track').addEventListener('click',()=>{send({action:'copy-track'});$('copy-menu').hidden=true;});
function showAbout(){list.hidden=true;$('menu').setAttribute('aria-expanded','false');$('about-overlay').hidden=false;$('about-close').focus();}
function hideAbout(){$('about-overlay').hidden=true;$('menu').focus();}
$('about-close').addEventListener('click',hideAbout);
$('about-overlay').addEventListener('click',e=>{if(e.target===$('about-overlay'))hideAbout();});
document.addEventListener('keydown',e=>{if(e.key==='Escape'&&!$('about-overlay').hidden)hideAbout();});
$('update-badge').addEventListener('click',showAbout);
$('check-update').addEventListener('click',()=>send({action:$('check-update').dataset.available==='true'?'open-update':'check-update'}));
$('about-site').addEventListener('click',e=>{e.preventDefault();send({action:'open-site'});});
$('about-donate').addEventListener('click',e=>{e.preventDefault();send({action:'open-donation'});});
function renderUpdate(data){
  const status=data.state||'idle', available=status==='available'&&!!data.urlAvailable;
  const button=$('check-update');
  $('update-badge').hidden=status!=='available'; $('update-inline').hidden=status!=='available';
  $('update-status').hidden=true;
  button.disabled=status==='checking'; button.dataset.available=String(available);
  button.classList.toggle('is-checking',status==='checking'); button.classList.toggle('is-available',available);
  const labels={idle:'Проверить обновления',checking:'Проверка обновлений',available:available?'Скачать обновление':'Обновление недоступно',current:'У вас актуальная версия',unavailable:'Обновления недоступны',error:'Ошибка проверки — повторить'};
  $('check-update-label').textContent=labels[status]||labels.error;
}
window.chrome.webview.addEventListener('message',e=>{
  if(e.data.kind==='startup-reveal'){document.body.classList.add('is-revealed');return;}
  if(e.data.kind==='show-about'){showAbout();return;}
  if(e.data.kind==='update'){renderUpdate(e.data);return;}
  if(e.data.kind==='progress'){if(state&&state.id===e.data.id&&state.trackKey===e.data.trackKey){state.trackElapsed=e.data.trackElapsed;state.upcomingTrackKey=e.data.upcomingTrackKey;renderTonearm();}return;}
  if(e.data.kind==='cover'){if(state&&e.data.id===state.id&&e.data.trackKey===state.trackKey){const revision=++coverRevision, data=e.data.data;trackReady=false;renderCover();setTimeout(()=>{if(revision!==coverRevision)return;if(data){$('track-art').dataset.track=shownTrack;$('track-art').src=data;}else $('track-art').removeAttribute('src');},matchMedia('(prefers-reduced-motion: reduce)').matches?0:320);}return;}
  state=e.data; renderTonearm(); $('station-name').textContent=(state.listeners==null?'—':state.listeners)+' СЛУШАЮТ · '+(state.station||'Нет станций'); $('placeholder-name').textContent=state.station||'NET FM';
  showMetadata(state.title||'',state.artist||'');
  root.classList.toggle('is-playing',state.audibleState); root.classList.toggle('is-live',state.audibleState); root.classList.toggle('is-connecting',state.playing&&(!state.audibleState||state.switching)); $('play').setAttribute('aria-label',state.playing?'Пауза':'Включить радио'); $('play').disabled=!state.ready;
  const layoutLabel=state.compact?'Горизонтальная компоновка':'Вертикальная компоновка'; $('compact').setAttribute('aria-label',layoutLabel); $('compact').title=layoutLabel; $('volume').value=state.volume; $('mute').setAttribute('aria-pressed',String(state.muted));
  const track=state.id+':'+state.trackKey; if(track!==shownTrack){shownTrack=track;coverRevision++;trackReady=false;renderCover();}
  if ($('station-art').dataset.url !== state.stationArt) { stationReady=false; $('station-art').dataset.url=state.stationArt; $('station-art').removeAttribute('src'); if(state.stationArt) $('station-art').src=state.stationArt; renderCover(); }
  list.replaceChildren(); for(const s of state.stations){const b=document.createElement('button');b.type='button';b.textContent=s.Name;if(s.Id===state.id)b.setAttribute('aria-current','true');b.addEventListener('click',()=>{send({action:'station',id:s.Id});list.hidden=true;$('menu').setAttribute('aria-expanded','false');});list.append(b);} const about=document.createElement('button');about.type='button';about.className='nfp__about-option';about.textContent='О приложении';about.addEventListener('click',showAbout);list.append(about);fitStationMenu();
  $('quality').replaceChildren(); for(const stream of state.streams){const b=document.createElement('button');b.type='button';b.textContent=stream.label;b.classList.toggle('is-active',stream.active);b.setAttribute('aria-pressed',String(stream.active));b.addEventListener('click',()=>send({action:'stream',index:stream.index}));$('quality').append(b);}
  reportLayout();
});
$('station-art').addEventListener('load',()=>{stationReady=true;renderCover();});
$('station-art').addEventListener('error',()=>{stationReady=false;renderCover();});
$('track-art').addEventListener('load',()=>{if($('track-art').dataset.track!==shownTrack)return;trackReady=true;renderCover();});
$('track-art').addEventListener('error',()=>{trackReady=false;renderCover();});
send({action:'ready'});
