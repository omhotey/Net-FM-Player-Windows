'use strict';
const audio = document.querySelector('#audio'), selector = document.querySelector('#station'), button = document.querySelector('#play'), status = document.querySelector('#status');
let stations = [], wanted = false, retry = null, attempt = 0, generation = 0;
function parse(data) {
  if (!Array.isArray(data) || data.length > 200) throw Error('Некорректный каталог');
  const seen = new Set();
  return data.flatMap(entry => {
    const s = entry?.station, id = s?.shortcode, name = s?.name;
    if (typeof id !== 'string' || !/^[a-z0-9_-]{1,128}$/i.test(id) || typeof name !== 'string' || !name.trim() || name.length > 200 || seen.has(id)) return [];
    const mounts = (Array.isArray(s.mounts) ? s.mounts.slice(0, 50) : []).filter(m => {
      try { const u = new URL(m.url); return u.protocol === 'https:' && u.host === 'stream.net-fm.ru' && !u.username && !u.password && ['mp3','aac','ogg'].includes(String(m.format).toLowerCase()); } catch { return false; }
    });
    if (!mounts.length) return [];
    seen.add(id); return [{id, name: name.trim(), url: (mounts.find(m => m.is_default) || mounts[0]).url}];
  });
}
function render(list) {
  const selected = selector.value; stations = list; selector.replaceChildren();
  for (const s of list) { const opt = document.createElement('option'); opt.value = s.id; opt.textContent = s.name; selector.append(opt); }
  if (list.some(s => s.id === selected)) selector.value = selected;
  selector.disabled = button.disabled = !list.length;
}
async function catalogue() {
  try { const res = await fetch('/catalogue', {cache:'no-store'}); if (!res.ok) throw Error(); const list = parse(await res.json()); if (!list.length) throw Error(); render(list); localStorage.setItem('netfm-catalogue', JSON.stringify(list)); status.textContent = 'Выберите станцию и нажмите «Слушать».'; }
  catch { if (!stations.length) { try { const cached = JSON.parse(localStorage.getItem('netfm-catalogue')); if (Array.isArray(cached)) { const valid = cached.filter(s => { try { const u = new URL(s.url); return typeof s.name === 'string' && typeof s.id === 'string' && u.protocol === 'https:' && u.host === 'stream.net-fm.ru' && !u.username && !u.password; } catch { return false; } }); render(valid); } } catch {} } status.textContent = stations.length ? 'Каталог недоступен. Показан сохранённый список.' : 'Каталог недоступен. Проверьте сеть и обновите список.'; }
}
function stop() { wanted = false; generation++; clearTimeout(retry); audio.pause(); audio.removeAttribute('src'); audio.load(); button.textContent = '▶ Слушать'; status.textContent = 'Пауза'; }
function reconnect() { if (!wanted || retry) return; status.textContent = 'Связь прервалась. Пробуем подключиться снова…'; const delay = Math.min(30000, 2000 * 2 ** Math.min(attempt++, 4)); retry = setTimeout(() => { retry = null; start(); }, delay); }
async function start() { if (!wanted) return; const station = stations.find(s => s.id === selector.value); if (!station) return; const current = ++generation; clearTimeout(retry); retry = null; status.textContent = `Подключаем ${station.name}…`; audio.src = station.url; audio.load(); try { await audio.play(); } catch { if (current === generation && wanted) reconnect(); } }
button.addEventListener('click', () => { if (wanted) stop(); else { wanted = true; button.textContent = '❚❚ Пауза'; start(); } });
selector.addEventListener('change', () => { if (wanted) { attempt = 0; start(); } });
audio.addEventListener('playing', () => { if (wanted) { attempt = 0; status.textContent = 'В эфире'; } });
audio.addEventListener('waiting', () => { if (wanted) status.textContent = 'Буферизация…'; });
audio.addEventListener('error', reconnect);
audio.addEventListener('stalled', reconnect);
audio.addEventListener('ended', reconnect);
window.addEventListener('online', () => { catalogue(); if (wanted) start(); });
window.addEventListener('offline', () => { if (wanted) reconnect(); });
document.querySelector('#refresh').addEventListener('click', catalogue);
catalogue();
