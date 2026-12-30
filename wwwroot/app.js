'use strict';
// Interface do Analisador LoL. JavaScript puro, sem framework e sem animações, para pesar o mínimo possível.
// Regra visual: em cada tela, o dado principal fica em destaque; o resto fica discreto ou some.

const S = {
  champs: {}, items: {}, runes: {}, trees: {}, spells: {}, champList: [],
  settings: null, state: null, patch: '', version: '',
  page: 'profile', wasLive: false,
  tier: null, tierPos: 'TOP',
  query: '', champSel: null, champPos: null, champMode: 'classic',
  tierMode: 'classic', modeTier: {}, augments: {},
  modal: null, runeIdx: 0, runePick: {},
  openMatch: null, md: {}, // partida aberta no perfil e detalhes já lidos (por gameId)
  builds: {}, loading: {},
};

const POS = ['TOP', 'JUNGLE', 'MID', 'ADC', 'SUPPORT'];
const POS_NAME = { TOP: 'Topo', JUNGLE: 'Selva', MID: 'Meio', ADC: 'Atirador', SUPPORT: 'Suporte' };
const POS_SHORT = { TOP: 'TOP', JUNGLE: 'SELVA', MID: 'MEIO', ADC: 'ATIR', SUPPORT: 'SUP' };
const SHARDS = {
  5008: 'Força adaptável', 5005: 'Velocidade de ataque', 5007: 'Aceleração de habilidade', 5010: 'Velocidade de movimento',
  5001: 'Vida (escala)', 5011: 'Vida', 5013: 'Tenacidade e resist. a lentidão', 5002: 'Armadura', 5003: 'Resistência mágica',
};
const TIERS = [['all', 'Todos os elos'], ['gold_plus', 'Ouro+'], ['platinum_plus', 'Platina+'], ['emerald_plus', 'Esmeralda+'],
  ['diamond_plus', 'Diamante+'], ['master_plus', 'Mestre+'], ['challenger', 'Desafiante']];
const REGIONS = [['global', 'Mundial'], ['br', 'Brasil'], ['na', 'América do Norte'], ['euw', 'Europa Oeste'], ['kr', 'Coreia']];
const RANK_PT = { IRON: 'Ferro', BRONZE: 'Bronze', SILVER: 'Prata', GOLD: 'Ouro', PLATINUM: 'Platina', EMERALD: 'Esmeralda',
  DIAMOND: 'Diamante', MASTER: 'Mestre', GRANDMASTER: 'Grão-Mestre', CHALLENGER: 'Desafiante', 'SEM ELO': 'Sem elo' };
const PHASE_PT = { Desconectado: 'Cliente fechado', None: 'Menu principal', Lobby: 'No saguão', Matchmaking: 'Procurando partida',
  ReadyCheck: 'Partida encontrada', ChampSelect: 'Seleção de campeões', GameStart: 'Carregando partida', InProgress: 'Em partida',
  Reconnect: 'Reconectar', WaitingForStats: 'Fim de jogo', PreEndOfGame: 'Fim de jogo', EndOfGame: 'Fim de jogo' };
const PHASE_SHORT = { Desconectado: 'LoL fechado', None: 'No menu', Lobby: 'Saguão', Matchmaking: 'Na fila', ReadyCheck: 'Aceitar',
  ChampSelect: 'Seleção', GameStart: 'Carregando', InProgress: 'Em jogo', Reconnect: 'Reconectar', WaitingForStats: 'Fim de jogo',
  PreEndOfGame: 'Fim de jogo', EndOfGame: 'Fim de jogo' };
const MODES = ['classic', 'aram', 'mayhem', 'arena', 'urf', 'nexus'];
const MODE_NAME = { classic: "Summoner's Rift", aram: 'ARAM', mayhem: 'ARAM com aprimoramentos', arena: 'Arena', urf: 'URF', nexus: 'Nexus Blitz', tft: 'Teamfight Tactics', unsupported: 'Modo sem estatísticas' };
const MODE_SHORT = { classic: 'Rift', aram: 'ARAM', mayhem: 'Mayhem', arena: 'Arena', urf: 'URF', nexus: 'Nexus', tft: 'TFT' };
const MODE_SLUG = { aram: 'aram', mayhem: 'aram-mayhem', arena: 'arena', urf: 'urf', nexus: 'nexus-blitz' };
const RARITY = { 8: ['Prismático', 'prism'], 4: ['Ouro', 'gold'], 1: ['Prata', 'silver'] };
const DRAKES = { Fire: ['Infernal', '#ff6a3d'], Water: ['Oceano', '#3fb6e8'], Earth: ['Montanha', '#b98a52'], Air: ['Nuvens', '#d8ecf6'],
  Hextech: ['Hextec', '#34e0e8'], Chemtech: ['Quimtec', '#8fd14f'], Elder: ['Ancião', '#b78cff'] };

const ICON = {
  chain: '<svg class="i" viewBox="0 0 24 24"><path d="M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1"/><path d="M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1"/></svg>',
  tower: '<svg class="i" viewBox="0 0 24 24"><path d="M6 21h12M8 21V11h8v10M6 11h12V5h-2.5v2.5h-2V5h-3v2.5h-2V5H6z"/></svg>',
  inhib: '<svg class="i" viewBox="0 0 24 24"><path d="M12 3 20 12 12 21 4 12z"/></svg>',
  baron: '<svg class="i" viewBox="0 0 24 24"><path d="M12 3c-4 0-7 3-7 7 0 3 2 5 3 6v4h8v-4c1-1 3-3 3-6 0-4-3-7-7-7z"/><path d="M10 11h.01M14 11h.01"/></svg>',
  herald: '<svg class="i" viewBox="0 0 24 24"><path d="M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/></svg>',
  grubs: '<svg class="i" viewBox="0 0 24 24"><circle cx="12" cy="13" r="5"/><path d="M12 4v4M5 8l3 2M19 8l-3 2M4 15h3M17 15h3"/></svg>',
  drake: '<svg class="i" viewBox="0 0 24 24"><path d="M12 3c2 3 5 4.5 5 8.5a5 5 0 0 1-10 0c0-2 1-3.5 2-4.5 0 2 1 3 2 3 0-3 0-5 1-7z"/></svg>',
};

// ------------------------------------------------------------------ comunicação com o C#
let seq = 0;
const pending = new Map();
function call(method, params = {}) {
  return new Promise((resolve, reject) => {
    const id = ++seq;
    pending.set(id, { resolve, reject });
    window.chrome.webview.postMessage({ id, method, params });
  });
}
window.chrome.webview.addEventListener('message', (e) => {
  const m = e.data;
  if (m.event === 'state') {
    S.state = m.data;
    renderStatus();
    renderUpdateAsk();
    autoTab();
    if (S.page === 'live' || S.page === 'profile') renderPage();
    return;
  }
  if (m.event === 'toast') { toast(m.text); return; }
  if (m.event === 'update') { renderUpdate(m.data); return; }
  const p = pending.get(m.id);
  if (!p) return;
  pending.delete(m.id);
  m.error !== undefined ? p.reject(new Error(m.error)) : p.resolve(m.result);
});

// ------------------------------------------------------------------ utilidades
const $ = (sel) => document.querySelector(sel);
const esc = (s) => String(s ?? '').replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const pct = (v, d = 1) => (v * 100).toFixed(d).replace('.', ',') + '%';
const num = (v) => Number(v || 0).toLocaleString('pt-BR');
const dec = (v, d = 1) => Number(v || 0).toFixed(d).replace('.', ',');
const signed = (v) => (v > 0 ? '+' : v < 0 ? '−' : '±') + num(Math.abs(v));
const sgnCls = (v) => (v > 0 ? 'good' : v < 0 ? 'bad' : 'muted');
const wrCls = (v) => (v >= 0.515 ? 'good' : v <= 0.485 ? 'bad' : '');
const norm = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
const cname = (id) => S.champs[id]?.name ?? '—';
const mmss = (t) => `${Math.floor(t / 60)}:${String(Math.floor(t % 60)).padStart(2, '0')}`;
const tierName = (k) => TIERS.find((t) => t[0] === k)?.[1] ?? k;
const regionName = (k) => REGIONS.find((t) => t[0] === k)?.[1] ?? k;
/** Título de seção: texto discreto à esquerda, complemento opcional à direita. */
const sec = (title, aside = '') => `<div class="sec"><span>${title}</span>${aside ? `<span class="aside">${aside}</span>` : ''}</div>`;
/** Número em destaque com a legenda embaixo. */
const kpi = (value, label, cls = '', size = '') => `<div class="kpi ${size}"><b class="${cls}">${value}</b>${label ? `<span>${label}</span>` : ''}</div>`;
const emptyState = (title, text, extra = '') => `<div class="empty"><div><b>${title}</b><p>${text}</p>${extra}</div></div>`;
const sw = (key, label, title = '') => `<label class="switch"${title ? ` title="${esc(title)}"` : ''}><input type="checkbox" data-set="${key}" ${S.settings?.[key] ? 'checked' : ''}>${label}</label>`;
/** Quantas linhas cabem na altura da janela (as listas nunca rolam: mostram o que cabe). */
// Escala: a tela cresce junto com a janela (base: 960×620 de área útil) para o conteúdo ocupar o espaço livre.
// Cresce 60% do que a janela cresceu (até 1,4x); o resto do espaço vai para linhas maiores e mais informação.
let Z = 1;
function applyZoom() {
  const raw = Math.min((innerWidth - 64) / 960, innerHeight / 620);
  Z = Math.round(Math.max(1, Math.min(1.4, 1 + (raw - 1) * 0.6)) * 100) / 100;
  const m = $('#main');
  m.style.zoom = Z === 1 ? '' : String(Z);
  m.style.height = Z === 1 ? '' : `${innerHeight / Z}px`;
}
/** Altura útil em pixels da interface (já descontada a escala). */
const VH = () => innerHeight / Z;
applyZoom();
const fitRows = (reserve, rowH, min, max) => Math.max(min, Math.min(max, Math.floor((VH() - reserve) / rowH)));

function champImg(id, cls = '') {
  const c = S.champs[id];
  if (!c) return `<div class="ci ${cls}"></div>`;
  return `<img class="ci ${cls}" src="${c.icon}" alt="" data-tt="c:${id}" loading="lazy" decoding="async">`;
}
function itemImg(id, cls = '') {
  const it = S.items[id];
  if (!it) return id ? `<div class="ii ${cls}" title="Item ${id}"></div>` : `<div class="ii ${cls} empty-slot"></div>`;
  return `<img class="ii ${cls}" src="${it.icon}" alt="" data-tt="i:${id}" loading="lazy" decoding="async">`;
}
function itemStep(step, cls = '') {
  return `<div class="item ${step.status}">${itemImg(step.itemId, cls)}</div>`;
}
function runeImg(id, cls = '') {
  const r = S.runes[id];
  return r ? `<img class="ri ${cls}" src="${r.icon}" alt="" data-tt="r:${id}" loading="lazy">` : '';
}
function treeImg(id) {
  const t = S.trees[id];
  return t ? `<img class="ri tree" src="${t.icon}" alt="" data-tt="t:${id}">` : '';
}
function spellImg(id, cls = 'i24') {
  const s = S.spells[id];
  return s ? `<img class="ii ${cls}" src="${s.icon}" alt="" data-tt="s:${id}">` : '';
}
function tierBadge(t) { return t ? `<span class="tier t${t}" title="Tier ${t} no meta">T${t}</span>` : ''; }

/** Elo curto. Para outros jogadores o cliente da Riot não informa as derrotas (vem sempre 0): mostra só as vitórias. */
function rankText(r) {
  if (!r) return '';
  if (r.tier === 'SEM ELO') return 'Sem elo';
  const base = `${RANK_PT[r.tier] ?? r.tier} ${r.division}`;
  if (!r.losses) return base;
  const games = r.wins + r.losses;
  return `${base} · <span class="${wrCls(r.wins / games)}">${pct(r.wins / games, 0)}</span>`;
}

// ---------- grupos (duo, trio…): cor por grupo, distinta entre os times
const PARTY_NAME = { 2: 'Duo', 3: 'Trio', 4: 'Quarteto', 5: 'Grupo de 5' };
const partyColor = (p, enemy) => ((p.group - 1 + (enemy ? 1 : 0)) % 3) + 1;
function partyTag(p, enemy) {
  if (!p) return '';
  const title = p.exact ? 'Estão no mesmo grupo (informação do cliente do LoL)' : `Provável grupo: jogaram juntos em ${p.games} das últimas 20 partidas`;
  return `<span class="party g${partyColor(p, enemy)} ${p.exact ? '' : 'guess'}" title="${title}">${ICON.chain}${PARTY_NAME[p.size] ?? 'Grupo'}${p.exact ? '' : '?'}</span>`;
}
const partyAttr = (p, enemy) => (p ? ` data-party style="--pc:var(--p${partyColor(p, enemy)})"` : '');

function dmgBar(d, label) {
  if (!d) return '';
  return `<div class="dmg"><div class="row">${label ? `<span>${label}</span>` : ''}
      <span><span style="color:var(--phys)">Físico ${d.physical}%</span> · <span style="color:var(--magic)">Mágico ${d.magic}%</span>${d.true ? ` · <span style="color:var(--truedmg)">Verd. ${d.true}%</span>` : ''}</span></div>
    <div class="bar"><i style="width:${d.physical}%;background:var(--phys)"></i><i style="width:${d.magic}%;background:var(--magic)"></i><i style="flex:1;background:var(--truedmg)"></i></div></div>`;
}

// ---------- dica ao parar o mouse (itens, aprimoramentos, runas, feitiços, campeões)
const ROLE_PT = { Fighter: 'Lutador', Tank: 'Tanque', Mage: 'Mago', Assassin: 'Assassino', Marksman: 'Atirador', Support: 'Suporte' };
const AUG_RARITY = { prata: ['Prata', 'silver'], ouro: ['Ouro', 'gold'], prismatico: ['Prismático', 'prism'], evento: ['Especial', 'silver'] };
/** Conteúdo da dica. As descrições (desc) já vêm do C# como HTML seguro (texto escapado, só marcações simples). */
function tipHtml(kind, id) {
  if (kind === 'i') {
    const it = S.items[id];
    if (!it) return '';
    return `<div class="tt-h"><img src="${it.icon}" alt=""><div><b>${esc(it.name)}</b><div class="tt-sub"><span class="coin"></span>${num(it.gold)}</div></div></div>
      ${it.desc ? `<div class="tt-d">${it.desc}</div>` : it.plaintext ? `<div class="tt-d">${esc(it.plaintext)}</div>` : ''}`;
  }
  if (kind === 'a') {
    const a = S.augments[id];
    if (!a) return '';
    const [rn, rc] = AUG_RARITY[a.rarity] ?? ['', 'silver'];
    return `<div class="tt-h">${a.icon ? `<img src="${a.icon}" alt="">` : ''}<div><b>${esc(a.name)}</b><div class="tt-sub r-${rc}">Aprimoramento ${rn.toLowerCase()}</div></div></div>
      <div class="tt-d">${a.desc || '<span class="muted">Sem descrição disponível para este aprimoramento.</span>'}</div>`;
  }
  if (kind === 'r') {
    const r = S.runes[id];
    return r ? `<div class="tt-h"><img src="${r.icon}" alt=""><div><b>${esc(r.name)}</b><div class="tt-sub">${esc(S.trees[r.treeId]?.name ?? '')}</div></div></div>${r.desc ? `<div class="tt-d">${r.desc}</div>` : ''}` : '';
  }
  if (kind === 't') { const t = S.trees[id]; return t ? `<div class="tt-h"><img src="${t.icon}" alt=""><b>${esc(t.name)}</b></div>` : ''; }
  if (kind === 's') {
    const s = S.spells[id];
    return s ? `<div class="tt-h"><img src="${s.icon}" alt=""><div><b>${esc(s.name)}</b>${s.cooldown ? `<div class="tt-sub">Recarga: ${esc(s.cooldown)} s</div>` : ''}</div></div>${s.desc ? `<div class="tt-d">${s.desc}</div>` : ''}` : '';
  }
  if (kind === 'c') {
    const c = S.champs[id];
    return c ? `<div class="tt-h"><img src="${c.icon}" alt=""><div><b>${esc(c.name)}</b><div class="tt-sub">${esc(c.title)}</div></div></div>
      <div class="tt-d muted">${c.tags.map((t) => ROLE_PT[t] ?? t).join(' · ')}</div>` : '';
  }
  return '';
}
let tipTimer, tipFor = null, tipX = 0, tipY = 0;
function placeTip() {
  const t = $('#tip');
  const w = t.offsetWidth, h = t.offsetHeight, m = 14;
  let x = tipX + m, y = tipY + m;
  if (x + w > innerWidth - 6) x = Math.max(6, tipX - w - m);
  if (y + h > innerHeight - 6) y = Math.max(6, tipY - h - m);
  t.style.transform = `translate(${x}px, ${y}px)`;
}
function hideTip() { clearTimeout(tipTimer); tipFor = null; const t = $('#tip'); if (t) t.hidden = true; }
document.addEventListener('mouseover', (e) => {
  const el = e.target.closest?.('[data-tt]');
  if (el === tipFor) return;
  hideTip();
  if (!el) return;
  tipFor = el;
  tipTimer = setTimeout(() => {
    if (tipFor !== el || !el.isConnected) return;
    const [kind, id] = el.dataset.tt.split(':');
    const html = tipHtml(kind, Number(id));
    if (!html) return;
    const t = $('#tip');
    t.innerHTML = html;
    t.hidden = false;
    placeTip();
  }, 250);
});
document.addEventListener('mousemove', (e) => { tipX = e.clientX; tipY = e.clientY; if (tipFor && !$('#tip').hidden) placeTip(); }, { passive: true });
document.documentElement.addEventListener('mouseleave', hideTip);
document.addEventListener('scroll', hideTip, true);
document.addEventListener('mousedown', hideTip);

let toastTimer;
function toast(msg) {
  const t = $('#toast');
  t.textContent = msg;
  t.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => (t.hidden = true), 4500);
}

const buildKey = (champ, pos, mode, ctx = '') => (mode && mode !== 'classic' ? `${champ}_${mode}` : `${champ}_${pos}${ctx ? '@' + ctx : ''}`);
/** Na seleção, builds da sua rota vêm ajustadas ao oponente e ao time inimigo: o contexto entra na chave do cache. */
function selCtx(pos, mode = 'classic') {
  const cs = S.state?.champSelect;
  return cs && (mode ?? 'classic') === 'classic' && pos && pos === cs.myPosition ? cs.buildCtx || '' : '';
}
async function getBuild(champ, pos, mode = 'classic', ctx = '') {
  const key = buildKey(champ, pos, mode, ctx);
  if (S.builds[key]) return S.builds[key];
  if (S.loading[key]) return null;
  S.loading[key] = true;
  try {
    const b = await call('build', { championId: champ, position: pos, mode, ctx });
    if (b) S.builds[key] = b;
    return b;
  } catch (e) {
    toast('Erro ao buscar build: ' + e.message);
    return null;
  } finally {
    delete S.loading[key];
  }
}

// ------------------------------------------------------------------ inicialização
async function init() {
  const r = await call('init');
  if (r.error) {
    $('#main').innerHTML = emptyState('Não foi possível carregar os dados do jogo', `${esc(r.error)}<br>Verifique a conexão com a internet e reabra o programa.`);
    return;
  }
  for (const c of r.static.champions) S.champs[c.id] = c;
  for (const i of r.static.items) S.items[i.id] = i;
  for (const x of r.static.runes) S.runes[x.id] = x;
  for (const x of r.static.trees) S.trees[x.id] = x;
  for (const x of r.static.spells) S.spells[x.id] = x;
  for (const x of r.static.augments ?? []) S.augments[x.id] = x;
  S.champList = r.static.champions;
  S.settings = r.settings;
  S.patch = r.patch;
  S.version = r.version;
  renderUpdate(r.update);
  if (r.updated) toast(`Atualizado para a versão ${r.updated}.`);
  S.state = r.state;
  renderStatus();
  autoTab();
  renderPage();
}

document.getElementById('nav').addEventListener('click', (e) => {
  const b = e.target.closest('button[data-page]');
  if (b) go(b.dataset.page);
});
/** Seleção ou partida começou: vai para "Ao vivo". Acabou: volta para "Perfil" (se estava em "Ao vivo"). */
/** Partida de TFT em andamento (a tela dela é a aba TFT). */
const inTft = () => S.state?.mode === 'tft' && !!S.state.client?.liveGame;

function autoTab() {
  const tft = inTft();
  if (tft !== !!S.wasTft) {
    S.wasTft = tft;
    if (tft && S.page !== 'tft') go('tft');
    else if (!tft && S.page === 'tft') go('profile');
  }
  const live = !!(S.state?.champSelect || S.state?.game);
  if (live && !S.wasLive) { S.wasLive = true; if (S.page !== 'live') go('live'); }
  else if (!live && S.wasLive) { S.wasLive = false; S.csPrev = null; S.runePick = {}; if (S.page === 'live') go('profile'); }
}

function go(page) {
  S.page = page;
  document.querySelectorAll('#nav button').forEach((b) => b.classList.toggle('active', b.dataset.page === page));
  renderPage();
}

function renderStatus() {
  const st = S.state;
  const c = st?.client;
  const key = S.settings?.overlayHotkey;
  const html = `<span class="dot ${c?.connected ? 'on' : ''}" title="${esc(c?.connected ? PHASE_PT[c.phase] ?? c.phase : 'Cliente do LoL fechado')}"></span>
    <div class="ph">${c?.connected ? esc(PHASE_SHORT[c.phase] ?? c.phase) : 'LoL fechado'}</div>
    ${st?.mode && st.mode !== 'classic' ? `<div class="md">${esc(MODE_SHORT[st.mode] ?? st.mode)}</div>` : ''}
    <div>${esc(st?.patch || S.patch)}</div>
    ${key ? `<kbd title="Mostra/esconde o app por cima do jogo">${esc(key)}</kbd>` : ''}`;
  const el = $('#status');
  if (el._last !== html) { el.innerHTML = html; el._last = html; }
}

/** Botão no pé da barra lateral (só no app instalado): um clique procura versão nova e, se houver, baixa, instala e reabre. */
function renderUpdate(u) {
  S.update = u;
  renderUpdateAsk();
  const b = $('#upd');
  b.hidden = !u;
  if (!u) return;
  const busy = u.requested && u.status !== 'Falhou';
  b.disabled = busy;
  b.classList.toggle('idle', !u.version);
  b.title = !u.version ? `Versão ${S.version}. Clique para procurar atualização.` : busy ? `Versão ${u.version}: ${u.status || 'preparando'}` : `Nova versão ${u.version} disponível. Clique para atualizar: leva menos de um minuto e o programa reabre sozinho.`;
  b.innerHTML = `<svg class="i" viewBox="0 0 24 24"><path d="M12 4v11M7 10l5 5 5-5M5 20h14"/></svg><span>${esc(busy ? (u.status || 'Preparando') : u.status === 'Falhou' ? 'Tentar de novo' : 'Atualizar')}</span>`;
}
/** Pergunta "atualizar agora?" no meio da tela. Nunca durante fila, seleção ou partida: espera acabar. */
function renderUpdateAsk() {
  const el = $('#updask');
  const u = S.update;
  const busy = ['Matchmaking', 'ReadyCheck', 'ChampSelect', 'GameStart', 'InProgress', 'Reconnect'].includes(S.state?.client?.phase);
  const show = !!u?.ask && !!u.version && !u.requested && !busy;
  el.hidden = !show;
  const html = show ? `<div class="modal ask" role="dialog" aria-modal="true" aria-label="Nova versão disponível">
    <h2>Nova versão disponível: ${esc(u.version)}</h2>
    <p>Você está na ${esc(u.current)}. A atualização leva menos de um minuto e o programa reabre sozinho.</p>
    <div class="actions"><button class="btn pri" data-upd="now">Atualizar agora</button><button class="btn ghost" data-upd="later">Depois</button></div></div>` : '';
  if (el._last !== html) { el.innerHTML = html; el._last = html; }
}
$('#updask').addEventListener('click', async (e) => {
  const v = e.target.closest('[data-upd]')?.dataset.upd;
  if (!v) return;
  $('#updask').hidden = true;
  try { const msg = await call(v === 'now' ? 'updateNow' : 'updateLater'); if (msg) toast(msg); } catch (x) { toast(x.message); }
});
$('#upd').addEventListener('click', async (e) => {
  const b = e.currentTarget;
  if (b.disabled) return;
  b.disabled = true;
  b.querySelector('span').textContent = 'Procurando';
  let msg, last = S.update;
  try { msg = await call('update'); } catch (x) { msg = x.message; }
  if (S.update === last) renderUpdate(last); // nada mudou: volta ao normal
  toast(msg);
});

function renderPage() {
  const main = $('#main');
  const roll = S.page === 'tft' ? $('#tftlist')?.scrollTop : 0; // redesenhar não pode voltar a lista para o topo
  const html = S.page === 'profile' ? renderProfilePage() : S.page === 'live' ? renderLive() : S.page === 'tier' ? renderTier() : S.page === 'champs' ? renderChamps() : S.page === 'tft' ? renderTft() : renderSettings();
  if (main._last !== html) { main.innerHTML = html; main._last = html; if (roll && $('#tftlist')) $('#tftlist').scrollTop = roll; if (tipFor && !tipFor.isConnected) hideTip(); }
  if (S.page === 'champs') { const q = $('#q'); if (q && document.activeElement !== q && S.focusSearch) { q.focus(); S.focusSearch = false; } }
}
// A quantidade de linhas das listas depende da altura da janela
let resizeTimer;
addEventListener('resize', () => { clearTimeout(resizeTimer); resizeTimer = setTimeout(() => { applyZoom(); if (S.settings) { renderPage(); if (S.modal) renderModal(); } }, 150); });

// ------------------------------------------------------------------ AO VIVO
function renderLive() {
  const st = S.state;
  if (!S.settings) return emptyState('Carregando…', '');
  if (!st) return emptyState('Procurando o cliente do LoL…', '');
  if (inTft()) return emptyState('Partida de TFT em andamento', 'As composições estão na aba TFT.', '<button class="btn" data-act="gotft">Ver composições</button>');
  if (st.champSelect) return renderChampSelect(st.champSelect);
  if (st.game) return renderGame(st.game);
  const c = st.client;
  if (!c.connected) return emptyState('Abra o League of Legends', 'O app se conecta sozinho assim que o cliente abrir. Ele fica na bandeja do Windows, perto do relógio.');
  if (['InProgress', 'GameStart', 'Reconnect'].includes(c.phase)) return emptyState('Partida carregando…', 'As informações aparecem assim que o jogo começar.');
  return emptyState('Nenhuma partida em andamento', `${esc(PHASE_PT[c.phase] ?? c.phase)}. Quando a seleção de campeões começar, esta tela abre sozinha.`,
    sw('autoAccept', 'Aceitar partidas automaticamente'));
}

function renderProfilePage() {
  const st = S.state;
  if (!S.settings) return emptyState('Carregando…', '');
  if (st?.profile) return renderProfile(st.profile, st.client);
  if (!st?.client?.connected) return emptyState('Abra o League of Legends', 'O seu perfil aparece aqui assim que o cliente abrir (depois fica guardado, mesmo com o cliente fechado).');
  return emptyState(`Conectado${st.client.summoner ? ' como ' + esc(st.client.summoner) : ''}`, 'Carregando o seu perfil…');
}

// ------------------------------------------------------------------ PERFIL (tela inicial)
const QUEUE_NAME = { 420: 'Solo/Duo', 440: 'Flex', 400: 'Normal', 430: 'Normal às cegas', 480: 'Escolha rápida',
  490: 'Escolha rápida', 450: 'ARAM', 2400: 'ARAM aprimorado', 1700: 'Arena', 1710: 'Arena', 1750: 'Arena 3x6', 900: 'URF', 1900: 'URF',
  1020: 'Todos por Um', 1300: 'Nexus Blitz', 0: 'Personalizada' };
const GAMEMODE_NAME = { CLASSIC: 'Normal', ARAM: 'ARAM', KIWI: 'ARAM aprimorado', CHERRY: 'Arena', URF: 'URF', ARURF: 'URF', NEXUSBLITZ: 'Nexus Blitz', ONEFORALL: 'Todos por Um', TFT: 'TFT', PRACTICETOOL: 'Treino' };
const queueName = (m) => QUEUE_NAME[m.queueId] ?? GAMEMODE_NAME[m.gameMode] ?? m.gameMode;
const RANK_COLOR = { IRON: '#8d8079', BRONZE: '#b9785a', SILVER: '#a9b4c0', GOLD: '#e3b95f', PLATINUM: '#4fc3b2', EMERALD: '#36c46e',
  DIAMOND: '#6f9cf5', MASTER: '#c07cf0', GRANDMASTER: '#f0646f', CHALLENGER: '#f6d68f' };
const RANK_ABBR = { MASTER: 'M', GRANDMASTER: 'GM', CHALLENGER: 'D' };
function ago(ms) {
  const m = Math.max(1, Math.round((Date.now() - ms) / 60000));
  if (m < 60) return `há ${m} min`;
  const h = Math.round(m / 60);
  if (h < 24) return `há ${h} h`;
  const d = Math.round(h / 24);
  return d === 1 ? 'ontem' : `há ${d} dias`;
}
const kdaRatio = (k, d, a) => (d ? dec((k + a) / d, 2) : 'Perfeito');
const hasDivision = (t) => !RANK_ABBR[t];

/** Elo principal (Solo/Duo) em destaque; Flex numa linha menor. */
function rankBlock(solo, flex, tft) {
  const games = (r) => r.wins + r.losses;
  const hero = solo?.tier
    ? `<div class="rank-hero" style="--rc:${RANK_COLOR[solo.tier] ?? 'var(--accent)'}">
        <div class="emb">${hasDivision(solo.tier) ? esc(solo.division) : RANK_ABBR[solo.tier]}</div>
        <div class="grow"><div class="lbl">Ranqueada Solo/Duo</div><div class="rk">${RANK_PT[solo.tier] ?? solo.tier}${hasDivision(solo.tier) ? ' ' + esc(solo.division) : ''}</div>
          <div class="rd">${solo.lp} PDL · ${solo.wins}V ${solo.losses}D</div></div>
        ${games(solo) ? kpi(pct(solo.wins / games(solo), 0), 'vitórias', wrCls(solo.wins / games(solo)), 'l') : ''}</div>`
    : `<div class="rank-hero"><div class="grow"><div class="lbl">Ranqueada Solo/Duo</div><div class="rk muted">Sem elo</div></div></div>`;
  const peak = solo?.highestTier ? `Pico ${RANK_PT[solo.highestTier] ?? solo.highestTier} ${hasDivision(solo.highestTier) ? esc(solo.highestDivision) : ''}` : '';
  const fl = flex?.tier ? `<span>Flex <b style="--rc:${RANK_COLOR[flex.tier]}">${RANK_PT[flex.tier] ?? flex.tier}${hasDivision(flex.tier) ? ' ' + esc(flex.division) : ''}</b> · ${flex.lp} PDL</span>` : '<span>Flex sem elo</span>';
  return `<div class="card">${hero}<div class="rank-mini">${fl}<span>${peak}</span></div>${tft?.tier ? `<div class="rank-mini"><span>TFT <b style="--rc:${RANK_COLOR[tft.tier]}">${RANK_PT[tft.tier] ?? tft.tier}${hasDivision(tft.tier) ? ' ' + esc(tft.division) : ''}</b> · ${tft.lp} PDL</span></div>` : ''}</div>`;
}

function renderProfile(p, c) {
  const solo = p.ranks.find((r) => r.queue === 'RANKED_SOLO_5x5');
  const flex = p.ranks.find((r) => r.queue === 'RANKED_FLEX_SR');
  const games = p.matches.filter((m) => !m.remake);
  const n = games.length;
  const wins = games.filter((m) => m.win).length;
  const k = games.reduce((s, m) => s + m.kills, 0), d = games.reduce((s, m) => s + m.deaths, 0), a = games.reduce((s, m) => s + m.assists, 0);
  const byChamp = {};
  for (const m of games) { const x = (byChamp[m.championId] ??= { id: m.championId, n: 0, w: 0 }); x.n++; x.w += m.win ? 1 : 0; }
  const top = Object.values(byChamp).sort((x, y) => y.n - x.n || y.w - x.w).slice(0, VH() >= 700 ? 6 : 4);
  // Maestrias: quantas linhas de 4 cabem embaixo dos outros cartões (a coluna fica sempre cheia)
  const mastRows = Math.max(1, Math.min(3, Math.floor((VH() - 484 - (top.length > 4 ? 44 : 0)) / 71)));
  const avg = (v) => (n ? dec(v / n) : '0');

  // Lista sem rolagem: mostra as partidas que cabem. Com uma partida aberta, o detalhe ocupa o lugar de algumas linhas
  // (a partida aberta continua visível) e só ele rola, se faltar espaço.
  S.profMatches = p.matches;
  const fit = fitRows(80, 44, 5, 20);
  const oi = S.openMatch ? p.matches.findIndex((m) => m.gameId === S.openMatch) : -1;
  let start = 0, count = fit;
  if (oi >= 0) {
    count = Math.max(1, fit - Math.min(fit - 1, Math.ceil(mdHeight(S.md[S.openMatch]) / 44)));
    start = Math.max(0, oi - count + 1);
  }
  const rows = p.matches.slice(start, start + count).map((m) => {
    const arena = m.placement > 0;
    const res = m.remake ? ['Refeita', 'remake'] : arena ? [`${m.placement}º lugar`, m.placement <= 4 ? 'win' : 'loss'] : m.win ? ['Vitória', 'win'] : ['Derrota', 'loss'];
    const extra = m.augments.map((id) => S.augments[id]?.icon ? `<img src="${S.augments[id].icon}" alt="" data-tt="a:${id}">` : '').join('');
    const open = m.gameId === S.openMatch;
    return `<div class="mrow ${res[1]}${open ? ' open' : ''}" data-act="match" data-g="${m.gameId}" title="${open ? 'Fechar (Esc)' : 'Ver a partida'}"><span class="rb"></span>
      <div class="click" data-act="champ" data-c="${m.championId}">${champImg(m.championId, 'c32')}</div>
      <div style="min-width:0"><div class="res ${res[1] === 'win' ? 'good' : res[1] === 'loss' ? 'bad' : 'muted'}">${res[0]}</div><div class="q one">${esc(queueName(m))}</div></div>
      <div class="kd tnum"><b>${m.kills}/${m.deaths}/${m.assists}</b><div class="small muted">${kdaRatio(m.kills, m.deaths, m.assists)} KDA</div></div>
      <div class="items">${m.items.map((id) => itemImg(id, 'i24')).join('')}${extra ? `<div class="maug" style="margin-left:6px">${extra}</div>` : ''}</div>
      <div class="when tnum">${mmss(m.duration)}<br>${ago(m.created)}</div>
    </div>${open ? matchDetailHtml(m) : ''}`;
  }).join('');

  const updated = new Date(p.updatedAt).toLocaleString('pt-BR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
  return `<div class="page"><div class="home-grid">
    <div class="col">
      <div class="card">
        <div class="pf"><div class="pf-icon"><img src="${p.icon}" alt=""><span class="lvl">${p.level}</span></div>
          <div class="grow"><div class="pf-name">${esc(p.name)} <span class="faint">#${esc(p.tag)}</span></div>
            <div class="small muted">Nível ${p.level}</div>
            <div class="bar" style="margin-top:6px"><i style="width:${p.levelPct}%;background:var(--accent)"></i></div></div></div>
        <div class="pf-bar"><span class="row" style="gap:6px"><span class="dot ${c.connected ? 'on' : ''}"></span>${c.connected ? esc(PHASE_PT[c.phase] ?? c.phase) : `Dados de ${updated}`}</span>
          ${sw('autoAccept', 'Aceitar partidas', 'Aceita sozinho quando a fila encontrar uma partida')}</div>
      </div>
      ${rankBlock(solo, flex, p.ranks.find((r) => r.queue === 'RANKED_TFT'))}
      <div class="card">${sec(`Últimas ${n} partidas`)}
        <div class="form3">${kpi(n ? pct(wins / n, 0) : '—', `${wins}V ${n - wins}D`, wrCls(n ? wins / n : 0), 'l')}${kpi(kdaRatio(k, d, a), 'KDA', '', 'l')}${kpi(`${avg(k)}/${avg(d)}/${avg(a)}`, 'média por jogo', '', '')}</div>
        <div class="tops">${top.map((x) => `<div class="top click" data-act="champ" data-c="${x.id}">${champImg(x.id, 'c28')}<div style="min-width:0"><div class="small one"><b>${esc(cname(x.id))}</b></div><div class="small muted">${x.n} jogo${x.n > 1 ? 's' : ''} · <span class="${wrCls(x.w / x.n)}">${pct(x.w / x.n, 0)}</span></div></div></div>`).join('')}</div>
      </div>
      ${p.mastery.length ? `<div class="card fill">${sec('Maiores maestrias')}<div class="masts">${p.mastery.slice(0, mastRows * 4).map((m) => `<div class="mast click" data-act="champ" data-c="${m.championId}">${champImg(m.championId, 'c32')}<b class="one" style="max-width:100%">${esc(cname(m.championId))}</b><span class="muted">${num(Math.round(m.points / 1000))} mil</span></div>`).join('')}</div></div>` : ''}
    </div>
    <div class="col"><div class="card fill">${sec('Partidas recentes', `${p.matches.length > 0 ? 'clique numa partida para ver os detalhes' : ''}`)}<div class="mlist">${rows || '<div class="muted">Sem partidas recentes.</div>'}</div></div></div>
  </div></div>`;
}

// ---------- detalhe de uma partida (abre ao clicar na linha; lido do cliente só nessa hora)
const MD_HEAD = 24, MD_ROW = 32, MD_GAP = 6, MD_PAD = 12; // mesmas medidas do CSS (.mt-h, .mp, .mdet)
/** Altura que o detalhe ocupa (para a lista abrir espaço para ele). Carregando: a de uma partida 5x5. */
function mdHeight(d) {
  const teams = d?.teams?.map((t) => t.players.length) ?? [5, 5];
  return teams.reduce((s, n) => s + MD_HEAD + n * MD_ROW, 0) + (teams.length - 1) * MD_GAP + MD_PAD;
}
const kilo = (v) => (v >= 1000 ? dec(v / 1000, 1) + 'k' : String(v));
function matchDetailHtml(m) {
  const d = S.md[m.gameId];
  if (!d || d.loading) return `<div class="mdet msg" style="height:${mdHeight(null)}px"><span class="muted">Carregando a partida…</span></div>`;
  if (d.error) return `<div class="mdet msg"><span class="muted">${esc(d.error)}</span></div>`;
  const all = d.teams.flatMap((t) => t.players);
  const maxDmg = Math.max(1, ...all.map((x) => x.damage));
  const mins = Math.max(1, d.duration / 60);
  const arena = d.teams.some((t) => t.placement > 0);
  const team = (t) => {
    const k = t.players.reduce((s, x) => s + x.kills, 0), de = t.players.reduce((s, x) => s + x.deaths, 0), a = t.players.reduce((s, x) => s + x.assists, 0);
    const gold = t.players.reduce((s, x) => s + x.gold, 0);
    const [label, cls] = m.remake ? ['Refeita', 'muted'] : arena ? [`${t.placement}º lugar`, t.win ? 'good' : 'muted'] : t.win ? ['Vitória', 'good'] : ['Derrota', 'bad'];
    const side = arena ? '' : `<span class="muted">${t.teamId === 200 ? 'Time vermelho' : 'Time azul'}</span>`;
    const obj = arena ? '' : [[ICON.tower, t.towers, 'Torres'], [ICON.drake, t.dragons, 'Dragões'], [ICON.baron, t.barons, 'Barões']]
      .filter((o) => o[1]).map((o) => `<span class="ob" title="${o[2]}">${o[0]}${o[1]}</span>`).join('');
    return `<div class="mteam ${m.remake ? '' : t.win ? 'win' : 'loss'}">
      <div class="mt-h"><div class="mt-r"><b class="${cls}">${label}</b>${side}<span class="tnum">${k}/${de}/${a}</span><span class="tnum tg">${kilo(gold)} de ouro</span></div>
        <span>KDA</span><span>Dano</span><span>Ouro</span><span>CS</span><span>${arena ? '' : 'Visão'}</span><span class="mt-o">${obj || 'Itens'}</span></div>
      ${t.players.map((x) => playerRow(x, maxDmg, mins, arena)).join('')}</div>`;
  };
  return `<div class="mdet">${d.teams.map(team).join('')}</div>`;
}
function playerRow(x, maxDmg, mins, arena) {
  const tree = S.trees[x.subStyle];
  const runes = x.keystone ? `${runeImg(x.keystone, 'r14')}${tree ? `<img class="ri r14" src="${tree.icon}" alt="" data-tt="t:${x.subStyle}">` : ''}` : '';
  const augs = x.augments.map((id) => S.augments[id]?.icon ? `<img src="${S.augments[id].icon}" alt="" data-tt="a:${id}">` : '').join('');
  const rank = x.rank?.tier ? (x.rank.tier === 'SEM ELO' ? '<span class="faint">Sem elo</span>'
    : `<span style="color:${RANK_COLOR[x.rank.tier] ?? 'var(--muted)'}">${RANK_PT[x.rank.tier] ?? x.rank.tier}${hasDivision(x.rank.tier) ? ' ' + esc(x.rank.division) : ''}</span>`) : '';
  const name = x.name ? `${esc(x.name)}${x.tag ? ` <span class="faint">#${esc(x.tag)}</span>` : ''}` : '<span class="faint">Oculto</span>';
  return `<div class="mp${x.isMe ? ' me' : ''}">
    <div class="mp-c click" data-act="champ" data-c="${x.championId}">${champImg(x.championId, 'c28')}<span class="lv">${x.level}</span></div>
    <div class="mp-s">${spellImg(x.spell1, 'i14')}${spellImg(x.spell2, 'i14')}</div>
    <div class="mp-s">${runes}</div>
    <div class="mp-n"><div class="one">${name}</div><div class="sub one">${arena && augs ? `<span class="maug">${augs}</span>` : rank}</div></div>
    <div class="tnum"><b>${x.kills}/${x.deaths}/${x.assists}</b><div class="sub">${kdaRatio(x.kills, x.deaths, x.assists)}</div></div>
    <div class="tnum" title="Dano causado a campeões">${num(x.damage)}<div class="bar"><i style="width:${Math.round((x.damage / maxDmg) * 100)}%"></i></div></div>
    <div class="tnum">${kilo(x.gold)}</div>
    <div class="tnum">${x.cs}<div class="sub">${dec(x.cs / mins)}/min</div></div>
    ${arena ? '<div></div>' : `<div class="tnum" title="Placar de visão${x.controlWards ? ` · ${x.controlWards} sentinela${x.controlWards > 1 ? 's' : ''} de controle` : ''}">${x.vision}${x.controlWards ? `<div class="sub">${x.controlWards} ctrl</div>` : ''}</div>`}
    <div class="mp-i">${x.items.slice(0, 6).map((id) => itemImg(id, 'i18')).join('')}${itemImg(x.items[6] ?? 0, 'i18 ward')}</div>
  </div>`;
}
async function toggleMatch(g) {
  if (S.openMatch === g) { S.openMatch = null; renderPage(); return; }
  S.openMatch = g;
  if (!S.md[g] || S.md[g].error) {
    S.md[g] = { loading: true };
    renderPage();
    const m = S.profMatches?.find((x) => x.gameId === g);
    try { S.md[g] = (await call('matchDetail', { gameId: g, demo: m })) ?? { error: 'Sem dados desta partida.' }; }
    catch (e) { S.md[g] = { error: 'Não foi possível ler a partida: ' + e.message }; }
  }
  if (S.page === 'profile') renderPage();
}

// ------------------------------------------------------------------ SELEÇÃO DE CAMPEÕES
function slotHtml(s, opp, enemy) {
  const cls = [s.isMe ? 'me' : '', opp ? 'opp-slot' : '', !s.locked && s.championId ? 'hover' : '', s.championId ? 'click' : ''].join(' ');
  const noLanes = S.state?.mode && S.state.mode !== 'classic';
  const conf = s.positionConfidence != null && s.positionConfidence < 0.95 ? `<small>${Math.round(s.positionConfidence * 100)}%</small>` : '';
  const pos = s.position ? `${POS_SHORT[s.position]}${conf}` : '?';
  const click = s.championId ? ` data-act="champ" data-c="${s.championId}" data-p="${s.position ?? ''}"` : '';
  const sub = [s.isMe ? 'Você' : s.name ? esc(s.name) : '', rankText(s.rank)].filter(Boolean).join(' · ');
  return `<div class="slot ${cls}"${click}${partyAttr(s.party, enemy)}>
    ${noLanes ? '' : `<div class="pos">${pos}</div>`}
    ${s.championId ? champImg(s.championId, 'c32') : '<div class="phc"></div>'}
    <div class="grow"><div class="nm">${s.championId ? esc(cname(s.championId)) : '<span class="faint">Escolhendo…</span>'}${partyTag(s.party, enemy)}</div>
      ${sub ? `<div class="sub one">${sub}</div>` : ''}</div></div>`;
}

function teamsCard(cs, opp, mode, fit = false) {
  const arena = mode === 'arena';
  const enemies = cs.enemies.some((e) => e.championId) || mode === 'classic';
  return `<div class="card teams ${fit ? 'fit' : 'fill'}">
    <div class="tsec">${sec(arena ? arenaTxt(cs.allies.length, 0).mine : 'Seu time')}${cs.allies.map((s) => slotHtml(s, false, false)).join('')}${dmgBar(cs.allyDamage, '')}</div>
    ${enemies ? `<div class="tsec them">${sec('Inimigo')}${cs.enemies.map((s) => slotHtml(s, opp && s.cellId === opp.cellId, true)).join('')}${dmgBar(cs.enemyDamage, '')}</div>` : ''}
  </div>`;
}

const REASON_CLS = (r) => (/Desvantagem|Fraco|Sem estat/.test(r) ? 'r' : /domina/.test(r) ? 'y' : 'g');
/** Sugestão: o número principal (vitória contra o oponente, ou geral) em destaque; motivos discretos numa linha. */
function sugRow(s, i, opts) {
  const reasons = s.reasons.slice(0, 2).map((r) => `<span class="${REASON_CLS(r)}">${esc(r)}</span>`).join(' · ') || 'Escolha estável no meta';
  let main, second = '';
  if (opts.arena) {
    main = kpi(s.avgPlace ? dec(s.avgPlace) + 'º' : '—', 'posição média');
    second = kpi(pct(s.winRate, 0), 'top 4', '', 'dim');
  } else if (opts.oppName && s.matchupWinRate != null) {
    main = kpi(pct(s.matchupWinRate), 'contra ' + esc(opts.oppName), wrCls(s.matchupWinRate));
    second = kpi(pct(s.winRate), 'geral', '', 'dim');
  } else {
    main = kpi(pct(s.winRate), opts.oppName ? 'geral' : 'vitórias', wrCls(s.winRate));
  }
  const tags = [
    s.source === 'seu' ? '<span class="tag me">seu</span>' : s.source === 'banco' ? '<span class="tag">banco</span>' : '',
    !s.owned && !opts.random ? '<span class="tag">não tem</span>' : '',
    s.synergy && s.synergy.lift >= 0.005 ? `<span class="tag syn" title="${esc(cname(s.championId))} + ${esc(cname(s.synergy.withChampionId))}: ${pct(s.synergy.winRate)} juntos em ${num(s.synergy.play)} jogos">${s.synergy.lanePartner ? 'dupla' : 'combina'} c/ ${esc(cname(s.synergy.withChampionId))}</span>` : '',
  ].join('');
  return `<div class="sug ${s.counter && opts.oppName ? 'ctr' : ''} ${i === 0 ? 'top' : ''} ${opts.preview === s.championId ? 'sel' : ''} ${s.source === 'seu' ? 'mine' : ''}" data-act="preview" data-c="${s.championId}" title="Escolhido em ${pct(s.pickRate)} das partidas · clique para ver a build&#10;${esc(s.reasons.join('\n'))}">
    <span class="n">${i + 1}</span>${champImg(s.championId, i === 0 ? 'c40' : 'c36')}
    <div class="grow"><div class="l1"><b>${esc(cname(s.championId))}</b>${s.counter && opts.oppName ? `<span class="tag ctr" title="Ganha de ${esc(opts.oppName)} mais do que a força geral dos dois explica">COUNTER</span>` : ''}${tierBadge(s.tier)}${tags}</div><div class="l2 one">${reasons}</div></div>
    ${second}${main}
    ${s.source === 'banco' ? `<button class="btn pri sm" data-act="bench" data-c="${s.championId}">Pegar</button>` : ''}
  </div>`;
}

function csHead(cs, extra) {
  const t = cs.secondsLeft;
  return `<div class="cs-head">
    ${t ? `<div class="timer ${t <= 10 ? 'low' : ''}" title="Segundos restantes">${t}</div>` : ''}
    <div class="grow" style="min-width:0"><div class="stage one">${cs.mode && cs.mode !== 'classic' ? `<span class="kick">${esc(MODE_NAME[cs.mode] ?? cs.mode)}</span>` : ''}${esc(cs.stage || 'Seleção de campeões')}</div>${extra.sub ?? ''}</div>
    ${extra.right ?? ''}
    <div class="toggles" title="Aplicados sozinhos quando o seu campeão é confirmado">
      ${extra.runes !== false ? sw('autoRunes', 'Runas e feitiços') : ''}${sw('autoItemSet', 'Build na loja')}</div>
  </div>`;
}

/** Campeão da coluna da build: o que você clicou na lista; senão o seu; senão a 1ª sugestão. */
function csPreviewChamp(cs) {
  if (cs.done) return cs.myChampionId; // confirmado: a coluna é sempre a do seu campeão
  if (S.csPrev && S.csPrev.mine !== cs.myChampionId) S.csPrev = null; // você trocou de campeão: volta para o seu
  return S.csPrev?.c ?? (cs.myChampionId || cs.suggestions[0]?.championId || 0);
}

/** Vitória contra o oponente com a mesma amostra da lista (a da build é só da região e daria outro número). */
function csVs(cs, champ, mine) {
  if (!cs.laneOpponent) return null;
  if (mine && cs.myMatchup) return { ...cs.myMatchup, championId: cs.laneOpponent.championId };
  const s = cs.suggestions.find((x) => x.championId === champ);
  return s?.matchupWinRate != null ? { championId: cs.laneOpponent.championId, winRate: s.matchupWinRate, play: s.matchupGames } : null;
}

/** Coluna da build na seleção (sempre preenchida: seu campeão ou a prévia de uma sugestão). */
function csBuild(cs, pos, mode) {
  const champ = csPreviewChamp(cs);
  if (!champ) return `<div class="card fill">${sec('Build')}<div class="muted">A build aparece assim que houver sugestões ou o seu campeão for escolhido.</div></div>`;
  const mine = champ === cs.myChampionId;
  const ctx = selCtx(pos, mode);
  const key = buildKey(champ, pos, mode, ctx);
  const b = mine && cs.myBuild ? cs.myBuild : S.builds[key];
  const idx = cs.suggestions.findIndex((x) => x.championId === champ);
  const title = mine ? (cs.myLocked ? '<b class="gold">Seu campeão</b>' : '<b class="gold">Seu campeão</b> · não confirmado') : `Prévia${idx >= 0 ? ` · sugestão ${idx + 1}` : ''}`;
  const aside = (!mine && cs.myChampionId ? `<button class="btn sm ghost" data-act="preview" data-c="0">Voltar ao seu</button>` : '')
    + (b ? `<button class="btn sm" data-act="champ" data-c="${b.championId}" data-p="${b.position}" data-m="${b.mode ?? mode}">Detalhes</button>` : '');
  let body;
  if (b) body = buildCompact(b, { spells: mode !== 'arena', opp: cs.laneOpponent?.championId, vs: csVs(cs, champ, mine), skills: VH() >= 670 });
  else if (b === false) body = `<div class="muted">Sem estatísticas de ${esc(cname(champ))} para esta rota.</div>`;
  else {
    if (!S.loading[key]) getBuild(champ, pos, mode, ctx).then((r) => { if (!r) S.builds[key] = false; if (S.page === 'live') renderPage(); });
    body = `<div class="muted">Carregando a build de ${esc(cname(champ))}…</div>`;
  }
  return `<div class="card fill build ${mine ? 'mine' : ''}">${sec(title, aside)}<div class="scroll">${body}</div></div>`;
}

function bansCard(cs, myPos, turn) {
  if (!cs.banSuggestions.length) return '';
  return `<div class="card bans ${turn ? 'turn' : ''}">${sec(turn ? '<b class="gold">Sua vez de banir</b>' : 'Sugestões de ban', 'sua vitória contra')}
    <div class="strip">${cs.banSuggestions.slice(0, 8).map((b) => `<div class="cell click" data-act="champ" data-c="${b.championId}" data-p="${myPos}" title="${esc(b.reasons.join('\n'))}">${champImg(b.championId, 'c32')}
      <span class="${b.matchupWinRate != null ? wrCls(b.matchupWinRate) || 'muted' : 'muted'}">${b.matchupWinRate != null ? pct(b.matchupWinRate, 0) : pct(b.winRate, 0)}</span></div>`).join('')}</div></div>`;
}

/**
 * Oponente de rota. Na ranqueada o cliente não diz a rota dos inimigos: o app mostra a chance de cada um
 * estar na sua rota e você confirma com um clique (as sugestões passam a usar só ele).
 */
function oppCard(cs, opp, oppName) {
  const picked = cs.enemies.filter((e) => e.championId);
  if (!opp && !picked.length) return '';
  const cands = cs.opponentCandidates ?? [];
  const chance = (cell) => cands.find((c) => c.cellId === cell)?.chance;
  const top = cands[0]?.chance ?? 1;
  const sure = cs.opponentManual || top >= 0.95;
  const label = cs.opponentManual ? 'Oponente · você escolheu' : sure ? 'Oponente de rota' : `Oponente provável · <span class="warn">${pct(top, 0)}</span>`;
  const others = picked.filter((e) => e.cellId !== opp?.cellId).map((e) => {
    const c = chance(e.cellId);
    return `<button class="opp-alt" data-act="opp" data-v="${e.cellId}" title="Marcar ${esc(cname(e.championId))} como meu oponente de rota">${champImg(e.championId, 'c22')}${c != null && !sure ? `<span>${pct(c, 0)}</span>` : ''}</button>`;
  }).join('');
  return `<div class="opp ${sure ? '' : 'unsure'}">${opp ? champImg(opp.championId, 'c32') : ''}<div>
      <div class="ol">${opp ? label : 'Quem é o seu oponente?'}</div>
      ${opp ? `<div class="on">${esc(oppName)}${cs.myMatchup ? ` <span class="${cs.myMatchup.winRate >= 0.5 ? 'good' : 'bad'}">· você ${pct(cs.myMatchup.winRate)}</span>` : ''}</div>` : ''}</div>
    ${others ? `<div class="opp-alts" title="${sure ? 'Trocar o oponente' : 'É outro? Clique nele'}">${others}${cs.opponentManual ? '<button class="opp-alt txt" data-act="opp" data-v="-1" title="Voltar a deduzir pelo meta">auto</button>' : ''}</div>` : ''}
  </div>`;
}

/**
 * Sinergia com o time: campeões para a sua rota que mais ganham junto com os aliados já escolhidos.
 * No bot (atirador/suporte) a dupla da rota vem primeiro; os outros aliados aparecem com o ícone do aliado.
 */
function synergyCard(cs) {
  const syn = cs.synergy ?? [];
  const mine = cs.mySynergy ?? [];
  if (!syn.length && !mine.length) return '';
  const lane = syn.filter((x) => x.lanePartner && x.lift >= 0);
  const partner = lane[0]?.withChampionId ?? mine.find((x) => x.lanePartner)?.withChampionId;
  const lift = (x) => `${x.lift >= 0 ? '+' : '−'}${dec(Math.abs(x.lift) * 100)}`;
  const tip = (x) => `${cname(x.championId)} + ${cname(x.withChampionId)}: ${pct(x.winRate)} de vitórias juntos em ${num(x.play)} jogos (${lift(x)} pontos acima do esperado pelos dois separados)`;
  const cell = (x, withIcon) => `<div class="cell click" data-act="preview" data-c="${x.championId}" title="${esc(tip(x))}">
      <div class="syn-ic">${champImg(x.championId, 'c32')}${withIcon ? `<i class="with">${champImg(x.withChampionId, 'c16')}</i>` : ''}</div>
      <span class="${x.lift >= 0.005 ? 'good' : ''}">${pct(x.winRate, 0)}</span></div>`;
  const others = syn.filter((x) => !x.lanePartner && x.lift >= 0.003 && !lane.some((y) => y.championId === x.championId)).sort((a, b) => b.lift - a.lift)
    .filter((x, i, a) => a.findIndex((y) => y.championId === x.championId) === i);
  const cells = [...lane.map((x) => cell(x, false)), ...others.map((x) => cell(x, true))].slice(0, 12).join('');
  const me = mine.length ? `<div class="small muted one" style="margin-top:4px">Seu ${esc(cname(cs.myChampionId))}: ${mine.map((x) => `com <b>${esc(cname(x.withChampionId))}</b> <span class="${x.lift >= 0 ? 'good' : 'bad'}">${pct(x.winRate)}</span>`).join(' · ')}</div>` : '';
  if (!cells && !me) return '';
  // Campeão confirmado: só como você combina com cada aliado
  if (cs.done) return mine.length ? `<div class="card">${sec(`${esc(cname(cs.myChampionId))} com o seu time`, '% de vitórias juntos')}<div class="strip">${mine.map((x) => `<div class="cell" title="${esc(tip(x))}">${champImg(x.withChampionId, 'c32')}<span class="${x.lift >= 0 ? 'good' : 'bad'}">${pct(x.winRate, 0)}</span></div>`).join('')}</div></div>` : '';
  return `<div class="card">${sec(lane.length ? `Dupla com <b>${esc(cname(partner))}</b>` : 'Combinam com o seu time', '% de vitórias juntos')}
    ${cells ? `<div class="strip">${cells}</div>` : ''}${me}</div>`;
}

/**
 * Coluna do meio depois que o seu campeão é confirmado: o confronto (com cada rival possível, se ainda houver dúvida),
 * o que comprar contra o time inimigo e as ameaças dele. As sugestões de campeão não servem mais.
 */
function csDone(cs) {
  const me = cs.myChampionId;
  const cands = (cs.opponentCandidates ?? []).filter((c, i) => i === 0 || c.chance >= 0.15).slice(0, 3);
  const rate = (c) => (c.championId === cs.laneOpponent?.championId ? cs.myMatchup : null) ?? cs.myBuild?.counters?.find((m) => m.championId === c.championId && m.play >= 100);
  const verdict = (m) => (!m ? ['Poucos jogos para comparar', 'muted'] : m.winRate >= 0.515 ? ['Você leva vantagem', 'good'] : m.winRate <= 0.485 ? ['Rival leva vantagem', 'bad'] : ['Confronto equilibrado', 'muted']);
  const duel = cands.map((c, i) => {
    const m = rate(c);
    const [txt, cls] = verdict(m);
    const sure = cs.opponentManual || c.chance >= 0.95;
    return `<div class="duel ${i ? 'alt' : ''}" title="${m ? `${pct(m.winRate)} em ${num(m.play)} jogos` : ''}">${champImg(me, i ? 'c28' : 'c44')}<span class="faint">vs</span>${champImg(c.championId, i ? 'c28' : 'c44')}
      <div class="grow" style="min-width:0"><div class="dn one">${esc(cname(c.championId))}${sure ? '' : ` <span class="warn">${pct(c.chance, 0)} de chance</span>`}</div><div class="ds one ${cls}">${txt}${m && !i ? ` <span class="faint">· ${num(m.play)} jogos</span>` : ''}</div></div>
      ${m ? kpi(pct(m.winRate), i ? '' : 'suas vitórias', wrCls(m.winRate), i ? '' : 'l') : ''}</div>`;
  }).join('');
  const foes = cs.enemies.filter((e) => e.championId).map((e) => ({ ...e, itemGold: 0 }));
  const items = (cs.situational ?? []).slice(0, VH() >= 700 ? 4 : 3);
  const sit = items.map((s) => `<div class="sit">${itemImg(s.itemId, 'i32')}<div class="grow" style="min-width:0">
      <div class="an"><span class="one">${esc(S.items[s.itemId]?.name ?? s.itemId)}</span></div><div class="rs one">${esc(s.reason)}</div></div></div>`).join('')
    || `<div class="muted small">${foes.length ? 'Nenhuma ameaça específica: siga a build.' : 'O time inimigo ainda não apareceu.'}</div>`;
  return `${duel ? `<div class="card">${sec('Seu confronto', cs.opponentManual || cands[0].chance >= 0.95 ? '' : 'não é ele? clique no certo lá em cima')}${duel}</div>` : ''}
    <div class="card fill sitc">${sec('Contra o time deles', items.length ? 'itens que valem nesta partida' : '')}${sit}${foes.length && cs.threats ? threatsHtml({ enemies: foes, threats: cs.threats }, items.length <= 2 ? 'big' : 'small') : ''}</div>`;
}

/** Linhas de sugestão que cabem na coluna do meio (descontando o que divide a coluna com elas). */
function sugCount(cs, extraCards) {
  const reserve = 24 + 54 + 52 + (cs.notice ? 34 : 0) + extraCards;
  return fitRows(reserve, 50, 4, 10);
}

function renderChampSelect(cs) {
  if (cs.mode && cs.mode !== 'classic') return renderModeSelect(cs);
  const opp = cs.laneOpponent;
  const oppName = opp ? cname(opp.championId) : '';
  const posButtons = POS.map((p) => `<button class="${cs.myPosition === p ? 'on' : ''}" data-act="pos" data-v="${p}">${POS_NAME[p]}</button>`).join('');
  const myPos = cs.myPosition ?? '';
  const preview = csPreviewChamp(cs);
  // Palpite fraco (menos de 50%) não conta como oponente: a lista é a geral, até ele aparecer
  const chance = cs.opponentManual ? 1 : cs.opponentCandidates?.[0]?.chance ?? 1;
  const known = !!opp && chance >= 0.5;
  const hasMu = known && cs.suggestions.some((x) => x.matchupWinRate != null);
  const syn = synergyCard(cs);
  const banTurn = cs.myTurnToBan;
  const showBans = !banTurn && !cs.done;
  const n = sugCount(cs, (syn ? 114 : 0) + (banTurn ? 100 : 0));
  const sugs = cs.suggestions.slice(0, n).map((s, i) => sugRow(s, i, { preview, oppName: hasMu ? oppName : '' })).join('');
  const sure = chance >= 0.95;
  const nCtr = cs.suggestions.slice(0, n).filter((x) => x.counter).length;
  const title = known ? `${nCtr ? 'Counters de' : 'Melhores contra'} <b class="bad">${esc(oppName)}</b>${sure ? '' : ' <span class="warn">(provável)</span>'}` : `Melhores para <b>${esc(POS_NAME[cs.myPosition] ?? 'sua rota')}</b>`;
  const hint = known || !cs.myPosition ? 'clique para ver a build' : '<span class="warn">rival ainda não escolheu</span>';
  return `<div class="page">
  ${csHead(cs, {
    sub: `<div class="sub"><span title="Rota ${esc(cs.positionSource)}">Rota</span><span class="seg">${posButtons}</span></div>`,
    right: oppCard(cs, opp, oppName),
  })}
  ${cs.notice ? `<div class="banner">${esc(cs.notice)}</div>` : ''}
  <div class="cs-grid">
    <div class="col">${teamsCard(cs, opp, 'classic')}</div>
    <div class="col">
      ${banTurn ? bansCard(cs, myPos, true) : ''}
      ${cs.done ? csDone(cs) : `<div class="card fill picks ${cs.myTurnToPick ? 'turn' : ''}">${sec(title, hint)}
        <div class="sug-list">${sugs || '<div class="muted">Sem sugestões ainda.</div>'}</div></div>`}
      ${syn}
    </div>
    <div class="col">${csBuild(cs, myPos, 'classic')}${showBans ? bansCard(cs, myPos, false) : ''}</div>
  </div></div>`;
}

function renderModeSelect(cs) {
  const mode = cs.mode;
  const random = mode === 'aram' || mode === 'mayhem';
  const mates = mode === 'arena' ? cs.allies.filter((a) => !a.isMe && a.championId) : [];
  const title = random ? 'Seu campeão e o banco' : mates.length ? `Melhores com <b>${esc(mates.map((m) => cname(m.championId)).join(' e '))}</b>` : `Melhores no <b>${esc(MODE_NAME[mode])}</b>`;
  const pos = mode.toUpperCase();
  const preview = csPreviewChamp(cs);
  const n = Math.min(random ? 8 : 12, sugCount(cs, 0));
  const sugs = cs.suggestions.slice(0, n).map((s, i) => sugRow(s, i, { arena: mode === 'arena', random, preview })).join('');
  return `<div class="page">
  ${csHead(cs, {
    sub: random && cs.rerollsRemaining ? `<div class="sub">${cs.rerollsRemaining} rerrolagem(ns) disponível(is)</div>` : '',
    right: mates.length ? `<div class="opp ally">${mates.map((m) => champImg(m.championId, 'c32')).join('')}<div><div class="ol">${mates.length > 1 ? 'Seu trio' : 'Sua dupla'}</div><div class="on">${esc(mates.map((m) => cname(m.championId)).join(' + '))}</div></div></div>` : '',
    runes: mode !== 'arena',
  })}
  ${cs.notice ? `<div class="banner">${esc(cs.notice)}</div>` : ''}
  <div class="cs-grid">
    <div class="col">${mode === 'arena' ? teamsCard(cs, null, mode, true) + arenaAugCard(cs, pos, mode) : teamsCard(cs, null, mode)}</div>
    <div class="col"><div class="card fill picks ${cs.myTurnToPick ? 'turn' : ''}">${sec(title, 'clique para ver a build')}<div class="sug-list">${sugs || '<div class="muted">Sem sugestões ainda.</div>'}</div></div></div>
    <div class="col">${csBuild(cs, pos, mode)}</div>
  </div></div>`;
}

/** Arena: aprimoramentos do campeão da coluna da build, embaixo da dupla (ocupa a coluna da esquerda). */
function arenaAugCard(cs, pos, mode) {
  const champ = csPreviewChamp(cs);
  const b = champ === cs.myChampionId && cs.myBuild ? cs.myBuild : S.builds[buildKey(champ, pos, mode, selCtx(pos, mode))];
  if (!b?.augments?.length) return '';
  const rows = Math.floor((VH() - 24 - 54 - 8 - (60 + cs.allies.length * 46) - 8 - 44 - 3 * 26) / 46);
  return `<div class="card fill aug-side">${sec(`Aprimoramentos · ${esc(cname(b.championId))}`)}${augmentsHtml(b, Math.max(1, Math.floor(rows / 3)), 'stack')}</div>`;
}

// ------------------------------------------------------------------ BUILD
/** Itens prismáticos (Arena): os melhores pela taxa de Top 4 (suavizada por amostra), com posição média. */
function prismaticHtml(b, owned = [], n = 6, compact = false) {
  if (!b.prismatic?.length) return '';
  const mean = b.prismatic.reduce((s, x) => s + x.winRate * x.play, 0) / Math.max(1, b.prismatic.reduce((s, x) => s + x.play, 0));
  const best = b.prismatic.filter((x) => x.pickRate >= 0.005 && S.items[x.ids[0]])
    .map((x) => ({ ...x, adj: (x.winRate * x.play + mean * 150) / (x.play + 150) })).sort((p, q) => q.adj - p.adj).slice(0, n);
  return `<div class="h3">Prismáticos recomendados</div><div class="prisms ${compact ? 'one' : ''}">${best.map((x, i) => {
    const it = S.items[x.ids[0]];
    const have = owned.includes(x.ids[0]);
    return `<div class="prism ${have ? 'have' : ''}" data-tt="i:${x.ids[0]}">
      <div class="item ${have ? 'comprado' : ''}">${itemImg(x.ids[0], 'i28')}</div>
      <div class="grow" style="min-width:0"><div class="an">${i + 1}. ${esc(it.name)}</div>
      <div class="small muted">${x.avgPlace ? `pos. ${dec(x.avgPlace)} · ` : ''}<span class="${wrCls(x.winRate)}">${pct(x.winRate, 0)}</span> top 4</div></div></div>`;
  }).join('')}</div>`;
}

function augmentsHtml(b, perGroup = 5, layout = '') {
  if (!b.augments?.length) return '';
  const cols = [...b.augments].sort((x, y) => y.rarity - x.rarity).map((g) => {
    const [name, cls] = RARITY[g.rarity] ?? ['Outros', 'silver'];
    const mean = g.augments.reduce((s, a) => s + a.winRate * a.play, 0) / Math.max(1, g.augments.reduce((s, a) => s + a.play, 0));
    const best = g.augments.filter((a) => a.pickRate >= 0.005 && S.augments[a.id])
      .map((a) => ({ ...a, adj: (a.winRate * a.play + mean * 150) / (a.play + 150) })).sort((x, y) => y.adj - x.adj).slice(0, perGroup);
    return `<div><div class="aug-title ${cls}">${name}</div>${best.map((a) => {
      const info = S.augments[a.id];
      return `<div class="aug" data-tt="a:${a.id}">${info?.icon ? `<img src="${info.icon}" alt="" loading="lazy">` : '<span class="ph2"></span>'}
        <div class="grow" style="min-width:0"><div class="an">${esc(info?.name ?? '#' + a.id)}</div>
        <div class="small muted">${a.avgPlace ? `pos. ${dec(a.avgPlace)} · ` : ''}<span class="${wrCls(a.winRate)}">${pct(a.winRate, 0)}</span></div></div></div>`;
    }).join('') || '<div class="muted small">Sem dados</div>'}</div>`;
  }).join('');
  return `<div class="augs ${layout}">${cols}</div>`;
}

const runesRow = (page, big = false) => page ? `<div class="runes">${runeImg(page.primary[0], 'key')}${page.primary.slice(1).map((id) => runeImg(id, big ? 'r28' : '')).join('')}
  <span class="sep"></span>${page.secondary.map((id) => runeImg(id, big ? 'r28' : '')).join('')}</div>` : '';

/** Campeão com build de magia e de dano físico: mostra só os itens que combinam com a página de runas (mesma regra do BuildStyle no C#). */
function forPage(b, page) {
  const st = page?.style;
  if (!st) return b;
  const only = (l) => { const ok = l.filter((x) => !x.style || x.style === st); return ok.length ? ok : l; };
  return { ...b, core: only(b.core).sort((x, y) => (x.style === st ? 0 : 1) - (y.style === st ? 0 : 1)), boots: only(b.boots), late: only(b.late), starters: only(b.starters) };
}
const STYLE_NAME = { ap: 'magia (AP)', ad: 'dano físico (AD)' };
/** Identifica a página de runas (mesmo formato do RuneKey no C#). */
const runeSig = (r) => [...r.primary, ...r.secondary].join(',');
/** Entre as 3 opções, a melhor contra o rival. Diferença menor que 1 ponto é empate: fica a recomendada. */
function bestRunes(list) {
  const known = list.filter((r) => r.vsRate != null);
  if (known.length < 2) return null;
  const top = known.reduce((a, r) => (r.vsRate > a.vsRate ? r : a));
  const page = list[0].vsRate != null && top.vsRate - list[0].vsRate < 0.01 ? list[0] : top;
  return { page, tie: known.some((r) => r !== page && Math.abs(r.vsRate - page.vsRate) < 0.01) };
}
/** As 3 opções de runas da seleção, com a vitória contra o rival e a melhor marcada; um clique escolhe (e importa, se for o seu campeão). */
function runeOpts(b, page, opp) {
  if (b.runes.length < 2) return '';
  const list = b.runes.slice(0, 3);
  const vs = opp && list.some((r) => r.vsRate != null);
  const best = vs ? bestRunes(list) : null;
  const name = esc(cname(opp));
  const rune = (r) => esc(S.runes[r.primary[0]]?.name ?? '');
  const btn = (r, i) => {
    const tip = [`${i ? `Opção ${i + 1}` : 'Recomendada'}: ${rune(r)} + ${esc(S.trees[r.subStyle]?.name ?? '')}`,
      best?.page === r ? `Melhor das ${list.length} contra ${name}` : '',
      vs && r.vsRate == null ? `Poucos jogos contra ${name}; ${pct(r.winRate)} de vitórias no geral`
        : vs ? `${pct(r.vsRate)} de vitórias estimadas contra ${name} (${pct(r.winRate)} em ${num(r.play)} jogos)` : `${pct(r.winRate)} de vitórias em ${num(r.play)} jogos`,
      r.style ? `Build de ${STYLE_NAME[r.style]}: os itens acompanham` : ''].filter(Boolean).join('&#10;');
    const rate = vs ? r.vsRate : r.winRate;
    return `<button class="ropt ${r === page ? 'on' : ''} ${best?.page === r ? 'best' : ''}" data-act="pickrunes" data-c="${b.championId}" data-p="${b.position}" data-k="${runeSig(r)}" title="${tip}">${runeImg(r.primary[0], 'r24')}${r.style ? `<i>${r.style.toUpperCase()}</i>` : treeImg(r.subStyle)}<span class="${rate != null && r.play >= 50 ? wrCls(rate) : 'muted'}">${rate != null ? pct(rate, 0) : '—'}</span></button>`;
  };
  const note = best ? `<div class="rbest"><b>Melhor contra ${name}:</b> ${rune(best.page)}${best.tie ? ' · quase empate' : ''}</div>`
    : opp ? `<div class="rbest none">Poucos jogos contra ${name} para comparar</div>` : '';
  return `<div class="ropts">${list.map(btn).join('')}</div>${note}`;
}

/** Resumo da build para a seleção de campeões: vitórias em destaque, depois runas, itens e habilidades. */
function buildCompact(b, opts = {}) {
  const mode = b.mode ?? 'classic';
  const isArena = mode === 'arena';
  const page = b.runes.find((r) => runeSig(r) === S.runePick[b.championId]) ?? b.runes[0];
  b = forPage(b, page);
  const late = b.late.filter((l) => !b.core[0]?.ids.includes(l.ids[0]) && !(S.items[l.ids[0]]?.into?.length)).slice(0, 6);
  const skill = b.skills[0];
  const known = (b.counters ?? []).filter((m) => m.play >= 100);
  const strong = [...known].sort((x, y) => y.winRate - x.winRate).slice(0, 6);
  const weak = [...known].sort((x, y) => x.winRate - y.winRate).slice(0, 6);
  const vs = opts.vs ?? (opts.opp ? (b.counters ?? []).find((m) => m.championId === opts.opp) : null);
  const mus = (list) => `<div class="val mus">${list.map((m) => `<div class="mu click" data-act="champ" data-c="${m.championId}" data-p="${b.position}" title="${esc(cname(m.championId))}: ${pct(m.winRate)} em ${num(m.play)} jogos">${champImg(m.championId, 'c28')}<span class="${wrCls(m.winRate)}">${pct(m.winRate, 0)}</span></div>`).join('')}</div>`;
  const hero = isArena && b.avgPlace ? kpi(dec(b.avgPlace, 2) + 'º', 'posição média', '', 'l') : kpi(pct(b.winRate), 'vitórias', wrCls(b.winRate), 'l');
  // Linhas da tabela: o espaço que sobra no cartão é dividido entre elas, até um limite (poucas linhas não ficam soltas)
  const kvRows = [page, b.runes.length > 1, true, b.starters[0], late.length, true, strong.length, weak.length].filter(Boolean).length;
  const withSkills = !isArena && skill?.order?.length && (opts.skills || kvRows <= 5);
  // Arena: prismáticos que cabem embaixo da tabela
  const prisms = isArena ? Math.max(3, Math.min(8, Math.floor((VH() - 270 - kvRows * 44) / 46))) : 0;
  return `<div class="bc-head">${champImg(b.championId, 'c44')}<div class="grow">
      <div class="name">${esc(cname(b.championId))} ${tierBadge(b.tier)}</div>
      <div class="meta">${mode === 'classic' ? POS_NAME[b.position] : esc(MODE_NAME[mode])} · ${num(b.play)} jogos${vs ? ` · <span class="${wrCls(vs.winRate)}">vs ${esc(cname(vs.championId))} ${pct(vs.winRate)}</span>` : ''}</div></div>
      ${hero}</div>
    ${b.reason && !(opts.opp && b.runes.length > 1 && b.vsChampionId && b.coreVsChampionId && !b.reason.includes(' · ')) ? `<div class="why" title="${esc(b.reason)}&#10;Runas e itens escolhidos primeiro pelo confronto de rota, depois ajustados ao time inimigo">${esc(b.reason)}</div>` : ''}
    <div class="kv" style="--r:${kvRows}">
      ${page ? `<span class="lbl">Runas</span><div class="val rcol">${runeOpts(b, page, opts.opp)}${runesRow(page)}</div>` : ''}
      <span class="lbl">Núcleo</span><div class="val items">${(b.core[0]?.ids ?? []).map((id, i) => (i ? '<span class="arrow">›</span>' : '') + itemImg(id, 'i32')).join('')}</div>
      ${b.starters[0] ? `<span class="lbl">Início</span><div class="val items">${b.starters[0].ids.map((id) => itemImg(id, 'i24')).join('')}
        ${b.boots.length ? `<span class="lbl" style="margin:0 2px 0 10px">Botas</span>${b.boots.slice(0, 2).map((x) => itemImg(x.ids[0], 'i24')).join('')}` : ''}</div>` : ''}
      ${late.length ? `<span class="lbl">Finais</span><div class="val items">${late.map((l) => itemImg(l.ids[0], 'i24')).join('')}</div>` : ''}
      <span class="lbl">Ordem</span><div class="val">${skill?.priority?.length ? `<span class="prio">${skill.priority.join(' › ')}</span>` : '<span class="muted">—</span>'}
        ${opts.spells !== false && b.spells[0] ? `<span style="margin-left:auto" class="items">${b.spells[0].ids.map((id) => spellImg(id, 'i24')).join('')}</span>` : ''}</div>
      ${strong.length ? `<span class="lbl good">Forte vs</span>${mus(strong)}` : ''}
      ${weak.length ? `<span class="lbl bad">Fraco vs</span>${mus(weak)}` : ''}
    </div>
    ${withSkills ? `<div class="bc-sk">${skillGrid(skill.order.slice(0, 18), null, 'wide')}</div>` : ''}
    ${isArena ? `<div class="bc-sk">${prismaticHtml(b, [], prisms, true)}</div>` : ''}`;
}

/** Build completa: janela de detalhes e página Campeões, em três colunas (runas | itens | confrontos). */
function renderBuild(b, opts = {}) {
  const c = S.champs[b.championId];
  const mode = b.mode ?? 'classic';
  const isArena = mode === 'arena';
  const page = b.runes[Math.min(S.runeIdx, b.runes.length - 1)] ?? b.runes[0];
  b = forPage(b, page);
  const sets = (arr, n) => arr.slice(0, n).map((s) => `<div class="bset"><div class="items">${s.ids.map((id, i) => (i ? '<span class="arrow">›</span>' : '') + itemImg(id, 'i32')).join('')}</div>
    <div class="meta"><b class="${wrCls(s.winRate)}">${pct(s.winRate)}</b><br>${pct(s.pickRate, 0)} escolha</div></div>`).join('');
  const known = b.counters.filter((m) => m.play >= 100).sort((a, z) => z.winRate - a.winRate);
  const nMu = Math.min(Math.floor(known.length / 2), VH() >= 740 ? 8 : VH() >= 680 ? 7 : 5) || Math.min(5, known.length);
  const wl = (list) => `<div class="wl">${list.map((m) => `<div class="w click" data-act="champ" data-c="${m.championId}" data-p="${b.position}">${champImg(m.championId, 'c24')}<span class="one">${esc(cname(m.championId))}</span><b class="${wrCls(m.winRate)}">${pct(m.winRate)}</b></div>`).join('')}</div>`;
  const skill = b.skills[0];
  const late = b.late.filter((l) => !b.core[0]?.ids.includes(l.ids[0]) && !(S.items[l.ids[0]]?.into?.length)).slice(0, 8);
  const partners = (b.synergies ?? []).filter((x) => x.play >= 60).map((x) => ({ ...x, adj: (x.winRate * x.play + b.winRate * 200) / (x.play + 200) }))
    .sort((p, q) => q.adj - p.adj).slice(0, 6);
  const hero = isArena && b.avgPlace ? kpi(dec(b.avgPlace, 2) + 'º', 'posição média', '', 'xl') : kpi(pct(b.winRate), 'vitórias', wrCls(b.winRate), 'xl');
  return `
  <div class="cd-head">${champImg(b.championId, 'c56')}
    <div><div class="name">${esc(c?.name)} ${tierBadge(b.tier)}</div><div class="small muted">${mode === 'classic' ? POS_NAME[b.position] : esc(MODE_NAME[mode])} · patch ${esc(b.patch)} · ${num(b.play)} jogos</div>${b.reason ? `<div class="why" title="${esc(b.reason)}">${esc(b.reason)}</div>` : ''}</div>
    <div class="stats">${hero}${isArena && b.avgPlace ? kpi(pct(b.firstRate ?? 0), '1º lugar', '', 'dim') + kpi(pct(b.winRate), 'top 4', '', 'dim') : ''}
      ${kpi(pct(b.pickRate), 'escolha', '', 'dim')}${b.banRate ? kpi(pct(b.banRate), 'banimento', '', 'dim') : ''}</div></div>
  <div class="cd-grid">
    <div>
      ${page ? `${sec('Runas', b.runes.length > 1 ? `<span class="seg">${b.runes.slice(0, 3).map((r, i) => `<button class="${r === page ? 'on' : ''}" data-act="runeidx" data-v="${i}" title="${esc(S.runes[r.primary[0]]?.name ?? '')}">${pct(r.pickRate, 0)}</button>`).join('')}</span>` : '')}
        ${runesRow(page, true)}<div class="shards">${page.shards.map((id) => esc(SHARDS[id] ?? id)).join(' · ')}</div>
        <div class="small muted" style="margin-top:2px">${pct(page.winRate)} vitórias · ${num(page.play)} jogos</div>` : ''}
      ${skill ? `<div class="h3">Habilidades ${skill.priority.length ? `<span class="prio" style="margin-left:6px">${skill.priority.join(' › ')}</span>` : ''}</div>${skillGrid(skill.order, opts.skillNow)}` : ''}
      ${b.spells.length ? `<div class="h3">Feitiços</div><div class="row">${b.spells.slice(0, 2).map((x) => `<div class="items">${x.ids.map((id) => spellImg(id, 'i28')).join('')}<span class="small muted" style="margin:0 8px 0 2px">${pct(x.pickRate, 0)}</span></div>`).join('')}</div>` : ''}
      ${VH() >= 680 && b.runes.length > 1 ? `<div class="h3">Outras páginas de runas</div>${b.runes.slice(0, 3).map((r, i) => (r === page ? '' : `<div class="rpage click" data-act="runeidx" data-v="${i}" title="Usar esta página">${runesRow(r)}<span class="small muted"><b class="${wrCls(r.winRate)}">${pct(r.winRate)}</b> · ${pct(r.pickRate, 0)} escolha</span></div>`)).join('')}` : ''}
    </div>
    <div>
      ${sec('Itens principais')}${sets(b.core, VH() >= 700 ? 5 : 3)}
      ${b.starters.length ? `<div class="h3">Iniciais</div>${sets(b.starters, 2)}` : ''}
      ${b.boots.length ? `<div class="h3">Botas</div><div class="items">${b.boots.slice(0, 3).map((x) => itemImg(x.ids[0], 'i28')).join('')}</div>` : ''}
      ${late.length ? `<div class="h3">Últimos itens</div><div class="items" style="flex-wrap:wrap">${late.map((l) => itemImg(l.ids[0], 'i28')).join('')}</div>` : ''}
    </div>
    <div>
      ${known.length ? `${sec('<span class="good">Forte contra</span>')}${wl(known.slice(0, nMu))}<div class="h3 bad">Fraco contra</div>${wl(known.slice(-nMu).reverse())}` : sec('Confrontos') + '<div class="muted small">Sem dados suficientes.</div>'}
      ${partners.length ? `<div class="h3">Melhores parceiros</div><div class="strip" style="flex-wrap:wrap">${partners.map((x) => `<div class="cell">${champImg(x.championId, 'c28')}<span class="${wrCls(x.winRate)}">${x.avgPlace ? dec(x.avgPlace) + 'º' : pct(x.winRate, 0)}</span></div>`).join('')}</div>` : ''}
    </div>
  </div>
  ${b.augments?.length ? `<div class="h3">Aprimoramentos recomendados</div>${augmentsHtml(b)}` : ''}
  ${prismaticHtml(b)}
  ${opts.actions ? `<div class="actions">
    ${b.runes?.length ? `<button class="btn pri" data-act="runes" data-c="${b.championId}" data-p="${b.position}" data-k="${runeSig(page)}">Importar runas</button>` : ''}
    <button class="btn" data-act="itemset" data-c="${b.championId}" data-p="${b.position}">Enviar build para a loja</button>
    ${opts.spellsAllowed ? `<button class="btn" data-act="spells" data-c="${b.championId}" data-p="${b.position}">Aplicar feitiços</button>` : ''}
    <button class="btn ghost" data-act="opgg" data-c="${b.championId}" data-p="${b.position}" data-m="${mode}">Abrir no op.gg</button></div>` : ''}`;
}

function skillGrid(order, nowIndex, cls = '') {
  const rows = ['Q', 'W', 'E', 'R'].map((k) => `<tr><td class="k">${k}</td>${order.map((o, i) => `<td class="${o === k ? 'on' : ''} ${nowIndex === i && o === k ? 'now' : ''}">${o === k ? i + 1 : ''}</td>`).join('')}</tr>`).join('');
  return `<table class="skills ${cls}">${rows}</table>`;
}

// ------------------------------------------------------------------ PARTIDA
function objectivesHtml(o, mode = 'classic') {
  if (mode === 'arena') return '';
  const it = (n, icon, title, content = n) => (n ? `<span class="obj" title="${title}">${icon}${content}</span>` : '');
  if (mode !== 'classic') return it(o.towers, ICON.tower, 'Torres destruídas') + it(o.inhibitors, ICON.inhib, 'Inibidores destruídos');
  const drakes = o.dragons.map((t) => `<span class="drake" style="background:${DRAKES[t]?.[1] ?? '#888'}" title="Dragão ${DRAKES[t]?.[0] ?? t}"></span>`).join('');
  return `<span class="obj" title="Torres destruídas">${ICON.tower}${o.towers}</span>`
    + it(o.dragons.length, ICON.drake, 'Dragões', drakes)
    + it(o.grubs, ICON.grubs, 'Larvas do Vazio') + it(o.heralds, ICON.herald, 'Arauto do Vale')
    + it(o.barons, ICON.baron, "Barão Na'Shor") + it(o.inhibitors, ICON.inhib, 'Inibidores destruídos');
}

/** Textos da Arena com o gênero certo: "Seu trio" / "Sua dupla", "dos outros 5 trios" / "das outras 7 duplas". */
const arenaTxt = (size, others) => size >= 3
  ? { mine: 'Seu trio', avg: `Média dos outros ${others} trios`, above: 'acima da média dos trios', below: 'abaixo da média dos trios' }
  : { mine: 'Sua dupla', avg: `Média das outras ${others} duplas`, above: 'acima da média das duplas', below: 'abaixo da média das duplas' };

/** Placar: a diferença de ouro no centro é o número principal; ouro e abates de cada lado ficam menores. */
function scoreboard(g) {
  const arena = g.mode === 'arena';
  const size = g.arenaTeamSize || Math.max(2, g.allies.length);
  const duos = arena ? Math.max(1, Math.round(g.enemies.length / size)) : 1;
  const at = arenaTxt(size, duos);
  const enemyGold = arena ? Math.round(g.enemyGold / duos) : g.enemyGold;
  const diff = g.allyGold - enemyGold;
  const total = g.allyGold + enemyGold;
  const allyPct = total ? (g.allyGold / total) * 100 : 50;
  const ao = g.allyObjectives, eo = g.enemyObjectives;
  const modeLbl = g.mode && g.mode !== 'classic' ? MODE_NAME[g.mode] : POS_NAME[g.myPosition] ?? '';
  const side = (cls, label, gold, kills, objs) => `<div class="sb-side ${cls}">
      <div class="t"><div class="lb ${cls === 'r' ? 'enemy' : 'ally'}">${label}</div><div class="gd"><span class="coin lg"></span>${num(gold)}</div><div class="k">${kills} abates</div></div>
      <div class="objs">${objs}</div></div>`;
  return `<div class="scorebar">
    ${side('', arena ? at.mine : 'Seu time', g.allyGold, ao.kills, objectivesHtml(ao, g.mode))}
    <div class="sb-mid" title="Diferença de ouro em itens (a Riot não informa o ouro guardado dos outros)">
      <div class="df ${sgnCls(diff)}">${signed(diff)}</div>
      <div class="tug"><i style="left:0;width:${allyPct}%;background:var(--ally)"></i><i style="left:${allyPct}%;right:0;background:var(--enemy)"></i></div>
      <div class="cap">${mmss(g.gameTime)} · ${esc(cname(g.me.championId))}${modeLbl ? ' · ' + esc(modeLbl) : ''}${arena ? ` · ${diff >= 0 ? at.above : at.below}` : ''}</div>
    </div>
    ${side('r', arena ? at.avg : 'Inimigo', enemyGold, arena ? Math.round(eo.kills / duos) : eo.kills, objectivesHtml(eo, g.mode))}
  </div>`;
}

/** Jogador numa linha compacta (lado direito espelhado). Itens só em janelas largas. */
function playerSide(p, side, enemy) {
  if (!p) return `<div class="pl ${side}"><span class="faint">—</span></div>`;
  const items = p.items.filter((x) => S.items[x]?.tags?.includes('Trinket') !== true);
  const click = `data-act="champ" data-c="${p.championId}" data-p="${p.position ?? ''}"`;
  const arena = S.state?.game?.mode === 'arena';
  const name = p.riotId.split('#')[0];
  return `<div class="pl ${side}"${partyAttr(p.party, enemy)}>
    <div class="av click ${p.isDead ? 'dead' : ''}" ${click} title="${esc(name)}${p.rank ? ' · ' + esc((RANK_PT[p.rank.tier] ?? p.rank.tier) + ' ' + (p.rank.division ?? '')) : ''}">${champImg(p.championId, 'c32')}<span class="lv">${p.level}</span>${p.isDead ? `<span class="rsp">${Math.ceil(p.respawn)}</span>` : ''}</div>
    <div class="who"><div class="nm"><span class="click one" ${click}>${esc(cname(p.championId))}</span>${p.isMe ? '<span class="tag me">você</span>' : ''}${partyTag(p.party, enemy)}</div>
      <div class="sm2 tnum"><b style="color:var(--text2)">${p.kills}/${p.deaths}/${p.assists}</b>${arena ? '' : ` · ${p.cs} CS`}</div>
      <div class="rk2 one">${esc(name)}${p.rank?.tier ? ` · ${rankText(p.rank)}` : ''}</div></div>
    <div class="items wide-only">${[0, 1, 2, 3, 4, 5].map((i) => itemImg(items[i] ?? 0, 'i20')).join('')}</div>
    <div class="pgold"><span class="coin"></span>${num(p.itemGold)}</div>
  </div>`;
}

function lanesBoard(g) {
  const rows = POS.map((pos) => ({ pos, a: g.allies.find((p) => p.position === pos), e: g.enemies.find((p) => p.position === pos) })).filter((r) => r.a || r.e);
  const extraA = g.allies.filter((p) => !POS.includes(p.position)), extraE = g.enemies.filter((p) => !POS.includes(p.position));
  for (let i = 0; i < Math.max(extraA.length, extraE.length); i++) rows.push({ pos: null, a: extraA[i], e: extraE[i] });
  const max = Math.max(1500, ...rows.map((r) => Math.abs((r.a?.itemGold ?? 0) - (r.e?.itemGold ?? 0))));
  return `<div class="card lanes board">${rows.map((r) => {
    const d = (r.a?.itemGold ?? 0) - (r.e?.itemGold ?? 0);
    const w = Math.min(50, (Math.abs(d) / max) * 50);
    const dcs = (r.a?.cs ?? 0) - (r.e?.cs ?? 0);
    const dlv = (r.a?.level ?? 0) - (r.e?.level ?? 0);
    return `<div class="lane ${r.a?.isMe ? 'mine' : ''}">
      ${playerSide(r.a, 'l', false)}
      <div class="ldiff" title="CS ${signed(dcs)} · nível ${signed(dlv)}"><div class="p">${r.pos ? POS_SHORT[r.pos] : ''}</div>
        <div class="v ${sgnCls(d)}">${signed(d)}</div>
        <div class="bar2"><i style="${d >= 0 ? `left:50%;width:${w}%;background:var(--ally)` : `right:50%;width:${w}%;background:var(--enemy)`}"></i></div></div>
      ${playerSide(r.e, 'r', true)}
    </div>`;
  }).join('')}</div>`;
}

function teamsBoard(g) {
  const sorted = (l) => [...l].sort((a, b) => b.itemGold - a.itemGold);
  const col = (list, enemy, title) => `<div class="card lanes board" style="flex:1;min-width:0">${sec(`<span class="${enemy ? 'enemy' : 'ally'}">${title}</span>`)}
    ${sorted(list).map((p) => `<div class="lane one ${p.isMe ? 'mine' : ''}">${playerSide(p, 'l', enemy)}</div>`).join('')}</div>`;
  return `<div class="row boards">${col(g.allies, false, 'Seu time')}${col(g.enemies, true, 'Inimigo')}</div>`;
}

/** Arena: adversários em blocos pequenos (a partida não informa os times deles). */
function arenaFoes(g) {
  return `<div class="card fill">${sec(`<span class="enemy">Adversários</span> · ${g.enemies.length}`)}<div class="scroll"><div class="foes">${[...g.enemies].sort((a, b) => b.itemGold - a.itemGold).map((p) =>
    `<div class="foe click ${p.isDead ? 'dead' : ''}" data-act="champ" data-c="${p.championId}" title="${esc(p.riotId.split('#')[0])}"${partyAttr(p.party, true)}>${champImg(p.championId, 'c28')}
      <div class="grow" style="min-width:0"><div class="an">${esc(cname(p.championId))}</div><div class="small muted tnum">${p.kills}/${p.deaths}/${p.assists} · <span class="coin"></span>${num(p.itemGold)}</div></div></div>`).join('')}</div></div></div>`;
}

/** Destaque principal da partida: o que comprar agora (e a habilidade a subir); depois o caminho da build. */
const PET_NOTE = Object.fromEntries([[[1101, 1107], 'queima e lentidão'], [[1102, 1106], 'velocidade'], [[1103, 1105], 'escudo']].flatMap(([ids, t]) => ids.map((id) => [id, t])));
function buyCard(g, extra = '') {
  const next = g.nextItem ? S.items[g.nextItem] : null;
  const opp = g.laneOpponent;
  const jg = g.jungleItem;
  const buyPet = jg && g.nextItem === jg.itemId && jg.status !== 'comprado';
  const pet = jg ? `<span class="lbl">Selva</span><div class="val items jg">${itemStep(jg, 'i28')}${buyPet ? g.jungleExtra.map((id) => '<span class="arrow">+</span>' + itemImg(id, 'i24')).join('') : ''}<span class="one">${esc(PET_NOTE[jg.itemId] ?? '')}</span></div>` : '';
  const shop = g.sameAsShop ? '<span class="tag good" title="Os mesmos itens do conjunto AL na loja do jogo">= loja</span>'
    : g.opponentManual ? '<span class="tag" title="A loja do jogo só lê a build ao carregar a partida: procure estes itens pelo nome">fora da loja</span>'
    : g.build ? '<span class="tag" title="Nenhuma build do app foi enviada para a loja nesta partida">fora da loja</span>' : '';
  const aside = `${opp && g.myMatchup ? `vs ${esc(cname(opp.championId))} <b class="${wrCls(g.myMatchup.winRate)}">${pct(g.myMatchup.winRate)}</b>` : ''}${shop}`;
  const foes = g.mode === 'classic' && g.build ? g.enemies.filter((e) => e.championId) : [];
  const rivals = foes.length ? `<span class="lbl">Rival</span><div class="val rivals">${foes.map((e) => `<button class="opp-alt ${e.championId === opp?.championId ? 'on' : ''}" data-act="gopp" data-v="${e.championId}" title="${e.championId === opp?.championId ? `Build contra ${esc(cname(e.championId))}` : `Trocar a build para enfrentar ${esc(cname(e.championId))}`}">${champImg(e.championId, 'c22')}</button>`).join('')}${g.opponentManual ? '<button class="opp-alt txt" data-act="gopp" data-v="0" title="Voltar ao rival da sua rota e à build da loja">auto</button>' : ''}</div>` : '';
  const nsk = g.nextSkill ? `<div class="nsk"><b>${g.nextSkill}</b><span>habilidade</span></div>` : '';
  return `<div class="card buy">${sec(buyPet ? '<b class="gold">Item da selva</b>' : 'Próxima compra', aside)}
    ${next ? `<div class="next">${itemImg(g.nextItem, 'i52')}<div class="grow" style="min-width:0"><div class="nx">${esc(next.name)}</div><div class="cost"><span class="coin"></span>${num(next.gold)}${buyPet ? ' · primeira compra' : ''}</div></div>${nsk}</div>`
      : `<div class="next"><div class="grow ${g.build ? 'done-msg' : 'muted'}">${g.build ? 'Build principal completa' : 'Sem dados de build para este campeão/modo.'}</div>${nsk}</div>`}
    ${rivals || pet || g.corePath.length || g.lateOptions.length ? `<div class="kv">${rivals}${pet}
      ${g.corePath.length ? `<span class="lbl">Caminho</span><div class="val items">${g.corePath.map((s, i) => (i ? '<span class="arrow">›</span>' : '') + itemStep(s, 'i28')).join('')}${g.boots ? '<span class="arrow">+</span>' + itemStep(g.boots, 'i28') : ''}</div>` : ''}
      ${g.lateOptions.length ? `<span class="lbl">Opções</span><div class="val items">${g.lateOptions.map((s) => itemStep(s, 'i24')).join('')}</div>` : ''}
    </div>` : ''}${g.build?.reason ? `<div class="why" title="${esc(g.build.reason)}&#10;Build escolhida primeiro pelo confronto de rota, depois ajustada ao time inimigo">${esc(g.build.reason)}</div>` : ''}${extra}</div>`;
}

/** Itens contra o time inimigo e o tipo de dano deles. */
function sitCard(g, fill = true) {
  const t = g.threats;
  const sit = g.situational.length ? g.situational.slice(0, fill && VH() >= 700 ? 6 : 4).map((s) => `<div class="sit">${itemImg(s.itemId, 'i32')}<div class="grow" style="min-width:0">
      <div class="an"><span class="one">${esc(S.items[s.itemId]?.name ?? s.itemId)}</span>${g.sameAsShop ? (s.inShop ? '<span class="tag good" title="Também está no conjunto AL da loja">na loja</span>' : '<span class="tag" title="Não está no conjunto da loja: o time inimigo só apareceu depois que a build foi enviada (procure pelo nome na loja)">fora da loja</span>') : ''}</div>
      <div class="rs one">${esc(s.reason)}</div></div></div>`).join('')
    : '<div class="muted small">Nenhuma ameaça específica: siga a build.</div>';
  const chip = (label, ids) => (ids.length ? `${label}: <b>${ids.slice(0, 3).map((id) => esc(cname(id))).join(', ')}</b>` : '');
  const chips = [chip('Cura', t.healers), chip('Tanques', t.tanks), chip('Invisíveis', t.stealth)].filter(Boolean).join(' · ');
  return `<div class="card sitc ${fill ? 'fill' : ''}">${sec('Contra o time deles')}${sit}
    ${fill ? threatsHtml(g) : ''}
    <div class="foot">${dmgBar({ physical: t.physicalPct, magic: t.magicPct, true: t.truePct }, 'Dano inimigo')}
    ${chips ? `<div class="chips one">${chips}</div>` : ''}</div></div>`;
}

/**
 * Ameaças: os inimigos do mais rico para o mais pobre, com o tipo de dano, a função e se estão à frente ou atrás
 * do resto do time deles. Mostra só as linhas que cabem no cartão (as outras ficam em linhas de altura zero).
 */
function threatsHtml(g, before = '') {
  const list = [...g.enemies].filter((p) => p.championId).sort((a, b) => b.itemGold - a.itemGold);
  if (!list.length) return '';
  const avg = list.reduce((s, p) => s + p.itemGold, 0) / list.length;
  const t = g.threats;
  const rows = list.map((p) => {
    const c = S.champs[p.championId];
    const dt = !c ? '' : c.magic > c.attack + 2 ? '<span class="dt mag">Mágico</span>' : c.attack > c.magic + 2 ? '<span class="dt phys">Físico</span>' : '<span class="dt mix">Misto</span>';
    const role = c?.tags?.[0] ? ROLE_PT[c.tags[0]] ?? c.tags[0] : '';
    const flags = [t.healers.includes(p.championId) ? 'cura' : '', t.tanks.includes(p.championId) ? 'tanque' : '', t.stealth.includes(p.championId) ? 'invisível' : ''].filter(Boolean).join(' · ');
    const lead = avg > 0 ? p.itemGold / avg : 1;
    const state = lead >= 1.15 ? '<span class="tag bad" title="Mais ouro em itens que a média do time deles">forte</span>'
      : lead <= 0.85 ? '<span class="tag" title="Menos ouro em itens que a média do time deles">atrás</span>' : '';
    return `<div class="thr click ${p.isDead ? 'dead' : ''}" data-act="champ" data-c="${p.championId}" data-p="${p.position ?? ''}">${champImg(p.championId, 'c24')}
      <div class="grow" style="min-width:0"><div class="an one">${esc(cname(p.championId))} <span class="faint">${esc([role, flags].filter(Boolean).join(' · '))}</span></div></div>
      ${state}${dt}${before ? '' : `<span class="kd tnum">${p.kills}/${p.deaths}/${p.assists}</span>`}</div>`;
  }).join('');
  return `<div class="h3 thr-h">Ameaças${before ? '' : ' <span class="faint">· do mais rico ao mais pobre</span>'}</div><div class="thr-list ${before}">${rows}</div>`;
}

/** Ordem das habilidades da build (a próxima a subir marcada). Só entra quando sobra altura. */
function skillsCard(g) {
  const sk = g.build?.skills?.[0];
  if (!sk?.order?.length || VH() < 640) return '';
  return `<div class="card">${sec('Habilidades', sk.priority?.length ? `<span class="prio">${sk.priority.join(' › ')}</span>` : '')}
    ${skillGrid(sk.order.slice(0, 18), g.nextSkillIndex, 'wide')}</div>`;
}

function renderGame(g) {
  const me = g.me;
  if (!me) return emptyState('Lendo a partida…', '');
  if (g.mode === 'arena') {
    const mine = arenaTxt(g.arenaTeamSize || g.allies.length, 0).mine;
    return `<div class="page">${scoreboard(g)}
      ${g.arenaTeamKnown ? '' : '<div class="banner">Não deu para saber o seu time: o app não viu a seleção de campeões. Deixe-o aberto (pode ser na bandeja) antes da próxima.</div>'}
      <div class="game-grid arena">
        <div class="col">${buyCard(g)}${g.build?.prismatic?.length ? `<div class="card fill"><div class="scroll" style="margin-top:-10px">${prismaticHtml(g.build, me.items, VH() >= 680 ? 8 : VH() >= 640 ? 5 : 4, true)}</div></div>` : ''}</div>
        <div class="col"><div class="card fill">${sec('Aprimoramentos recomendados')}<div class="scroll">${g.build ? augmentsHtml(g.build, VH() >= 800 ? 5 : VH() >= 670 ? 4 : 3, 'stack') : '<div class="muted">Sem aprimoramentos.</div>'}</div></div></div>
        <div class="col"><div class="card lanes">${sec(`<span class="ally">${mine}</span>`)}${g.allies.map((p) => `<div class="lane one ${p.isMe ? 'mine' : ''}">${playerSide(p, 'l', false)}</div>`).join('')}</div>
          ${arenaFoes(g)}${sitCard(g, false)}</div>
      </div></div>`;
  }
  const board = g.mode && g.mode !== 'classic' ? teamsBoard(g) : lanesBoard(g);
  return `<div class="page">${scoreboard(g)}
    <div class="game-grid">
      <div class="col">${buyCard(g)}${skillsCard(g)}${sitCard(g, true)}</div>
      <div class="col">${board}</div>
    </div></div>`;
}

// ------------------------------------------------------------------ TIER LIST (agrupada por tier, só ícones e a taxa principal)
function modeTabs(current, act) {
  return `<div class="seg">${MODES.map((m) => `<button class="${current === m ? 'on' : ''}" data-act="${act}" data-v="${m}">${esc(MODE_SHORT[m])}</button>`).join('')}</div>`;
}

function tierRows(list, cellFn) {
  const by = {};
  for (const e of list) (by[e.tier || 5] ??= []).push(e);
  return `<div class="tiers scroll">${Object.keys(by).sort((a, b) => a - b).map((t) => `<div class="trow t${t}"><div class="tl">T${t}</div>
    <div class="tgrid">${by[t].sort((a, b) => (a.rank || 999) - (b.rank || 999)).map(cellFn).join('')}</div></div>`).join('')}</div>`;
}

function renderTier() {
  const mode = S.tierMode;
  const classic = mode === 'classic';
  const head = (sub, extra = '') => `<div class="tl-head"><div class="ptitle"><h1>Tier list</h1><span class="sub">${sub}</span></div>
    <span class="grow"></span>${extra}${modeTabs(mode, 'tmode')}</div>`;
  if (classic) {
    if (!S.tier) {
      call('tierList').then((t) => { S.tier = t || []; if (S.page === 'tier') renderPage(); }).catch((e) => toast(e.message));
      return `<div class="page">${head('')}${emptyState('Carregando a tier list…', '')}</div>`;
    }
    const rows = S.tier.filter((e) => e.position === S.tierPos && e.pickRate >= 0.002);
    const posTabs = `<div class="seg">${POS.map((p) => `<button class="${S.tierPos === p ? 'on' : ''}" data-act="tpos" data-v="${p}">${POS_NAME[p]}</button>`).join('')}</div>`;
    return `<div class="page">${head(`Patch ${esc(S.patch)} · ${esc(tierName(S.settings.tier))} · ${esc(regionName(S.settings.region))}`, posTabs)}
      ${tierRows(rows, (e) => `<div class="tc" data-act="openchamp" data-c="${e.championId}" data-p="${e.position}" title="${esc(cname(e.championId))} · vitórias ${pct(e.winRate)} · escolha ${pct(e.pickRate)} · banimento ${pct(e.banRate)} · ${num(e.play)} jogos">
        ${champImg(e.championId, 'c36')}<span class="${wrCls(e.winRate)}">${pct(e.winRate)}</span><span class="nm">${esc(cname(e.championId))}</span></div>`)}</div>`;
  }
  const list = S.modeTier[mode];
  if (!list) {
    call('modeList', { mode }).then((t) => { S.modeTier[mode] = t || []; if (S.page === 'tier') renderPage(); }).catch((e) => toast(e.message));
    return `<div class="page">${head(esc(MODE_NAME[mode]))}${emptyState('Carregando…', '')}</div>`;
  }
  const arena = mode === 'arena';
  const rows = list.filter((e) => e.pickRate >= 0.002);
  return `<div class="page">${head(`${esc(MODE_NAME[mode])} · patch ${esc(S.patch)} · ${esc(regionName(S.settings.region))}`)}
    ${tierRows(rows, (e) => `<div class="tc" data-act="openchamp" data-c="${e.championId}" data-m="${mode}" title="${esc(cname(e.championId))}${arena ? ` · posição média ${e.avgPlace ? dec(e.avgPlace, 2) : '—'} · 1º lugar ${pct(e.firstRate ?? 0)} · top 4 ${pct(e.winRate)}` : ` · vitórias ${pct(e.winRate)}`} · escolha ${pct(e.pickRate)} · ${num(e.play)} jogos">
      ${champImg(e.championId, 'c36')}<span class="${arena ? '' : wrCls(e.winRate)}">${arena ? (e.avgPlace ? dec(e.avgPlace) + 'º' : '—') : pct(e.winRate)}</span><span class="nm">${esc(cname(e.championId))}</span></div>`)}</div>`;
}

// ------------------------------------------------------------------ TFT
/** Composições do momento: a lista à esquerda e, à direita, a escolhida com os itens e do que cada um é feito. */
function renderTft() {
  const t = S.tft;
  const head = (sub) => `<div class="tl-head"><div class="ptitle"><h1>TFT</h1><span class="sub">${sub}</span></div></div>`;
  if (!t || Date.now() - S.tftAt > 6 * 3600e3) {
    if (!S.tftBusy) {
      S.tftBusy = true;
      call('tft').then((r) => { if (r || !S.tft) S.tft = r || { decks: [] }; }).catch((e) => { S.tft ??= { decks: [] }; toast(e.message); })
        .finally(() => { S.tftBusy = false; S.tftAt = Date.now(); if (S.page === 'tft') renderPage(); });
    }
    if (!t) return `<div class="page">${head('')}${emptyState('Carregando as composições…', 'Na primeira vez leva alguns segundos.')}</div>`;
  }
  if (!t.decks.length) return `<div class="page">${head('')}${emptyState('Não deu para carregar as composições', 'Confira a internet e tente de novo.', '<button class="btn" data-act="tftretry">Tentar de novo</button>')}</div>`;
  const sel = t.decks.find((d) => d.id === S.deck) ?? t.decks[0];
  return `<div class="page">${head(`Composições do patch ${esc(t.patch)} · Platina ou acima · todas as regiões`)}
    <div class="tft-grid"><div class="scroll tft-list" id="tftlist">${t.decks.map((d) => tftRow(t, d, d === sel)).join('')}</div>${tftDetail(t, sel)}</div></div>`;
}

const tftUnit = (t, u, cls = '') => {
  const c = t.champs[u.key] ?? { name: u.key, cost: 1, icon: '' };
  return `<span class="tu ${cls}" title="${esc(c.name)} · custa ${c.cost} de ouro · ${u.stars} estrela${u.stars > 1 ? 's' : ''}"><img class="cost${Math.min(c.cost, 5)}" src="${c.icon}" alt="" loading="lazy" decoding="async"><i class="${u.stars >= 3 ? 's3' : ''}">${'★'.repeat(u.stars)}</i></span>`;
};
const tftItem = (t, id, cls = '') => { const i = t.items[id]; return i ? `<img class="ii ${cls}" src="${i.icon}" alt="" title="${esc(i.name)}" loading="lazy" decoding="async">` : ''; };
const tftCost = (t, u) => t.champs[u.key]?.cost ?? 1;
const place = (v) => dec(v, 2) + 'º';
const placeCls = (v) => (v <= 4.3 ? 'good' : v >= 4.7 ? 'bad' : '');

function tftRow(t, d, on) {
  const units = [...d.units].sort((a, b) => tftCost(t, a) - tftCost(t, b));
  return `<div class="deck click ${on ? 'on' : ''} dt-${d.tier}" data-act="deck" data-v="${esc(d.id)}"><b class="dtier">${esc(d.tier)}</b>
    <div class="grow" style="min-width:0"><div class="dname one">${esc(d.name)}</div><div class="dunits">${units.map((u) => tftUnit(t, u)).join('')}</div></div>
    ${kpi(place(d.avgPlace), `top 4: ${pct(d.top4, 0)}`, placeCls(d.avgPlace))}</div>`;
}

function tftDetail(t, d) {
  const carry = d.units.filter((u) => u.items.length).sort((a, b) => b.core - a.core);
  const rest = d.units.filter((u) => !u.items.length).sort((a, b) => tftCost(t, a) - tftCost(t, b));
  // Componentes que mais aparecem nos itens da composição: o que pegar primeiro
  const need = {};
  for (const u of carry) for (const i of u.items) for (const c of t.items[i]?.from ?? []) need[c] = (need[c] ?? 0) + (u.core ? 1.01 : 1);
  const comps = Object.entries(need).sort((a, b) => b[1] - a[1]).slice(0, 5);
  const STYLE = { 1: 'bronze', 3: 'prata', 4: 'unico', 5: 'ouro', 6: 'prisma' };
  const traits = Object.entries(d.traits).map(([id, n]) => {
    const x = t.traits[id];
    const step = x?.steps.filter((s) => n >= s[0]).pop();
    return x && step && !x.unique ? { x, n, style: step[1] } : null;
  }).filter(Boolean).sort((a, b) => b.style - a.style || b.n - a.n);
  const item = (id) => { const i = t.items[id]; return i ? `<div class="ti" title="${esc(i.name)}${i.from.length ? ` = ${esc(i.from.map((c) => t.items[c]?.name ?? '').join(' + '))}` : ''}">${tftItem(t, id, 'i32')}<div>${i.from.map((c) => tftItem(t, c, 'i14')).join('')}</div></div>` : ''; };
  const tab = S.deckTab === 'augs' ? 'augs' : 'team';
  const tabs = `<div class="seg tft-tabs"><button class="${tab === 'team' ? 'on' : ''}" data-act="decktab" data-v="team">Time e itens</button><button class="${tab === 'augs' ? 'on' : ''}" data-act="decktab" data-v="augs">Aprimoramentos</button></div>`;
  return `<div class="card tft-det"><div class="scroll">
    <div class="bc-head"><div class="grow" style="min-width:0"><div class="dname big">${esc(d.name)}</div><div class="small muted">${num(d.games)} partidas · 1º lugar em ${pct(d.win, 0)}</div></div>
      ${kpi(place(d.avgPlace), 'posição média', placeCls(d.avgPlace), 'l')}${kpi(pct(d.top4, 0), 'top 4', '', 'l')}</div>
    ${tabs}${tab === 'augs' ? tftAugs(t, d) : `
    ${comps.length ? `<div class="h3">Componentes que mais usa</div><div class="tcomps">${comps.map(([c, n]) => `<span>${tftItem(t, c, 'i24')}<b>${Math.floor(n)}×</b></span>`).join('')}</div>` : ''}
    <div class="h3">Itens</div>
    ${carry.map((u) => `<div class="tcarry">${tftUnit(t, u, 'lg')}<div class="grow" style="min-width:0"><div class="an one">${esc(t.champs[u.key]?.name ?? u.key)}</div>${u.core ? '<span class="tag good">principal</span>' : ''}</div><div class="titems">${u.items.map(item).join('')}</div></div>`).join('')}
    ${rest.length ? `<div class="h3">Completam o time</div><div class="dunits">${rest.map((u) => tftUnit(t, u, 'lg')).join('')}</div>` : ''}
    ${traits.length ? `<div class="h3">Características</div><div class="ttraits">${traits.map(({ x, n, style }) => `<span class="tt-${STYLE[style] ?? 'bronze'}"><img src="${x.icon}" alt=""><b>${n}</b> ${esc(x.name)}</span>`).join('')}</div>` : ''}`}
  </div></div>`;
}

/** Aprimoramentos que combinam com a composição, por raridade (na partida os três oferecidos são da mesma). Sem taxa de vitória: a Riot não permite. */
function tftAugs(t, d) {
  const p = t.picks?.[d.id] ?? {};
  const groups = [['silver', 'Prata'], ['gold', 'Ouro'], ['prism', 'Prismático']].map(([k, label]) => (p[k]?.length ? `<div class="h3 tg-${k}">${label}</div><div class="taugs">${p[k].map((x) => {
    const a = t.augments[x.id];
    return `<div class="taug" title="${esc(a.desc)}">${a.icon ? `<img src="${a.icon}" alt="" loading="lazy" decoding="async">` : '<span class="noimg">★</span>'}<div style="min-width:0"><div class="an one">${esc(a.name)}</div><div class="rs">${esc(x.why)}</div></div></div>`;
  }).join('')}</div>` : '')).join('');
  return groups ? `${groups}<div class="small muted" style="margin-top:10px">Escolhidos pelo que cada um faz, não por estatística. Passe o mouse para ler a descrição.</div>`
    : '<div class="muted small" style="margin-top:10px">Não deu para carregar os aprimoramentos agora.</div>';
}

// ------------------------------------------------------------------ DETALHE DO CAMPEÃO (página e janela)
function champDetail(champ, posWanted, posAct, onLoad, mode = 'classic', modeAct = '') {
  const mtabs = modeAct ? modeTabs(mode, modeAct) : '';
  if (mode !== 'classic') {
    const key = buildKey(champ, null, mode);
    const b = S.builds[key];
    if (!b && !S.loading[key]) getBuild(champ, null, mode).then(onLoad);
    return { tabs: mtabs, pos: null, body: b ? renderBuild(b, { actions: true, spellsAllowed: !!S.state?.champSelect && mode !== 'arena' }) : '<div class="muted">Carregando build…</div>' };
  }
  if (!S.tier) { call('tierList').then((t) => { S.tier = t || []; onLoad(); }); return { tabs: mtabs, body: '<div class="muted">Carregando…</div>' }; }
  const positions = S.tier.filter((e) => e.championId === champ).sort((a, b) => b.roleRate - a.roleRate);
  const pos = positions.some((e) => e.position === posWanted) ? posWanted : positions[0]?.position ?? posWanted ?? null;
  const tabs = positions.map((e) => `<button class="${pos === e.position ? 'on' : ''}" data-act="${posAct}" data-v="${e.position}">${POS_NAME[e.position]} <span class="faint">${pct(e.roleRate, 0)}</span></button>`).join('');
  const ctx = selCtx(pos);
  const key = buildKey(champ, pos, 'classic', ctx);
  const b = pos ? S.builds[key] : null;
  if (pos && !b && !S.loading[key]) getBuild(champ, pos, 'classic', ctx).then(onLoad);
  const inSelect = !!S.state?.champSelect;
  return { tabs: mtabs + (tabs ? `<div class="seg">${tabs}</div>` : ''), pos, body: b ? renderBuild(b, { actions: true, spellsAllowed: inSelect }) : pos ? '<div class="muted">Carregando build…</div>' : '<div class="muted">Sem dados deste campeão no elo escolhido.</div>' };
}

// Janela por cima da tela (fica fora do <main> para não ser redesenhada a cada atualização da seleção)
function openChamp(champ, pos, mode) {
  const m = mode || (S.state?.mode && S.state.mode !== 'unsupported' ? S.state.mode : 'classic');
  S.modal = { champ, pos: m === 'classic' ? pos || null : null, mode: m };
  S.runeIdx = 0;
  renderModal();
}
function closeModal() { S.modal = null; renderModal(); }
function renderModal() {
  const el = $('#modal');
  if (!S.modal) { el.hidden = true; el.innerHTML = ''; return; }
  const d = champDetail(S.modal.champ, S.modal.pos, 'mpos', () => S.modal && renderModal(), S.modal.mode ?? 'classic', 'mmode');
  const keepScroll = el.querySelector('.modal')?.scrollTop ?? 0;
  el.innerHTML = `<div class="modal" role="dialog">
    <div class="row" style="justify-content:space-between;margin-bottom:12px"><div class="cd-tabs">${d.tabs ?? ''}</div>
      <button class="btn" data-act="closemodal" title="Fechar (Esc)">Fechar ✕</button></div>
    ${d.body}</div>`;
  el.hidden = false;
  el.querySelector('.modal').scrollTop = keepScroll;
}
document.addEventListener('keydown', (e) => {
  if (e.key !== 'Escape') return;
  if (S.modal) closeModal();
  else if (S.openMatch && S.page === 'profile') { S.openMatch = null; renderPage(); }
});
document.getElementById('modal').addEventListener('click', (e) => { if (e.target.id === 'modal') closeModal(); });

// ------------------------------------------------------------------ CAMPEÕES
function renderChamps() {
  if (S.champSel) {
    const d = champDetail(S.champSel, S.champPos, 'cpos', () => S.page === 'champs' && renderPage(), S.champMode, 'cmode');
    return `<div class="page"><div class="row" style="flex:none"><button class="btn ghost" data-act="closechamp">‹ Campeões</button><div class="cd-tabs grow">${d.tabs ?? ''}</div></div>
      <div class="card fill"><div class="scroll cd-wrap">${d.body}</div></div></div>`;
  }
  const q = norm(S.query);
  const list = S.champList.filter((c) => !q || norm(c.name).includes(q) || norm(c.key).includes(q));
  return `<div class="page"><div class="row" style="flex:none"><div class="ptitle"><h1>Campeões</h1><span class="sub">builds, runas e confrontos do patch ${esc(S.patch)}</span></div>
      <span class="grow"></span><input id="q" class="search" placeholder="Buscar campeão…" value="${esc(S.query)}" autocomplete="off"></div>
    <div class="grid scroll">${list.map((c) => `<button data-act="openchamp" data-c="${c.id}">${champImg(c.id, 'c44')}<span>${esc(c.name)}</span></button>`).join('') || '<div class="muted">Nenhum campeão encontrado.</div>'}</div></div>`;
}

document.addEventListener('input', (e) => {
  if (e.target.id === 'q') {
    S.query = e.target.value;
    const pos = e.target.selectionStart;
    renderPage();
    const q = $('#q');
    q.focus();
    q.setSelectionRange(pos, pos);
  }
});

// ------------------------------------------------------------------ AJUSTES
function renderSettings() {
  const s = S.settings;
  const opt = (list, v) => list.map(([k, l]) => `<option value="${k}" ${k === v ? 'selected' : ''}>${l}</option>`).join('');
  const row = (label, hint, control) => `<div class="opt"><div class="ol"><b>${label}</b>${hint ? `<small>${hint}</small>` : ''}</div>${control}</div>`;
  const tg = (key, title) => sw(key, '', title);
  return `<div class="page"><div class="ptitle" style="flex:none"><h1>Ajustes</h1><span class="sub">salvos automaticamente</span></div>
  <div class="scroll"><div class="set-grid">
    <div class="card">${sec('Dados do meta')}
      ${row('Elo das estatísticas', 'Mais alto = mais fiel ao meta, com menos partidas.', `<select data-set="tier">${opt(TIERS, s.tier)}</select>`)}
      ${row('Região', 'Mundial reúne todas.', `<select data-set="region">${opt(REGIONS, s.region)}</select>`)}
      ${row('Atualizar agora', 'O meta é baixado no máximo a cada 6 horas.', '<button class="btn sm" data-act="clearcache">Baixar dados novos</button>')}
    </div>
    <div class="card">${sec('Seleção de campeões')}
      ${row('Aceitar partidas sozinho', 'Aceita em até 2 s quando a fila encontrar, mesmo escondido.', tg('autoAccept'))}
      ${row('Build na loja do jogo', 'Cria o conjunto “AL …” com situacionais contra o time inimigo.', tg('autoItemSet'))}
      ${row('Runas e feitiços', 'Aplica ao confirmar o campeão (página própria “AL …”).', tg('autoRunes', 'Sem página livre, substitui a página atual na primeira vez'))}
      ${row('Flash na tecla', '', `<select data-set="flashKey">${opt([['D', 'D'], ['F', 'F']], s.flashKey)}</select>`)}
      ${row('Só campeões que você tem', '', tg('ownedOnly'))}
      ${row('Peso da sua maestria', '0 ignora; 2 favorece os que você mais joga.', `<div class="row" style="gap:8px"><input type="range" min="0" max="2" step="0.25" value="${s.masteryWeight}" data-set="masteryWeight"><span class="tnum" style="width:28px">${String(s.masteryWeight).replace('.', ',')}</span></div>`)}
    </div>
    <div class="card">${sec('No jogo')}
      ${row('Atalho para mostrar o app', 'Vale com o jogo em foco (modo “Sem bordas”).', `<select data-set="overlayHotkey">${opt([['Ctrl+X', 'Ctrl + X'], ['Ctrl+Shift+X', 'Ctrl + Shift + X'], ['Alt+X', 'Alt + X'], ['F10', 'F10'], ['', 'Desligado']], s.overlayHotkey ?? 'Ctrl+X')}</select>`)}
      ${row('Esconder ao começar a partida', 'Consumo quase zero no jogo; use o atalho para ver.', tg('minimizeOnGame'))}
    </div>
    <div class="card">${sec('Sistema')}
      ${row('Iniciar com o Windows', 'Abre escondido na bandeja, pronto para o atalho.', tg('startWithWindows'))}
      ${row('Abrir na seleção de campeões', 'A janela volta sozinha quando a seleção começa.', tg('autoShow'))}
      ${row('Prioridade baixa', 'O app cede a CPU para o jogo.', tg('lowPriority'))}
      ${row('Esconder na bandeja ao minimizar', 'Escondido, a tela congela e a partida não é lida. O X também só esconde.', tg('minimizeToTray'))}
    </div>
  </div></div>
  <div class="credits">Analisador LoL v${esc(S.version)} · Guilherme Silvestrini · <a href="#" data-act="github">github.com/devsilvver</a> · dados: Riot Data Dragon e op.gg · não é afiliado à Riot Games · para fechar: bandeja → botão direito → Sair</div>
  </div>`;
}

async function saveSettings(patch) {
  const ns = { ...S.settings, ...patch };
  const metaChanged = ns.tier !== S.settings.tier || ns.region !== S.settings.region;
  S.settings = await call('setSettings', { settings: ns });
  if (metaChanged) { S.tier = null; S.modeTier = {}; S.builds = {}; }
  renderStatus();
  renderPage();
}

document.addEventListener('change', (e) => {
  const k = e.target.dataset?.set;
  if (!k) return;
  let v = e.target.type === 'checkbox' ? e.target.checked : e.target.value;
  if (k === 'masteryWeight') v = Number(v);
  saveSettings({ [k]: v });
});

// ------------------------------------------------------------------ ações
document.addEventListener('click', async (e) => {
  const el = e.target.closest('[data-act]');
  if (!el) return;
  const { act, v } = el.dataset;
  const c = Number(el.dataset.c), p = el.dataset.p;
  switch (act) {
    case 'pos': await call('setPosition', { position: v }); break;
    case 'opp': await call('setOpponent', { cellId: Number(v) }); break;
    case 'gopp': await call('setGameOpponent', { championId: Number(v) }); break;
    case 'champ': openChamp(c, p, el.dataset.m); break;
    case 'match': toggleMatch(Number(el.dataset.g)); break;
    case 'preview': S.csPrev = c ? { c, mine: S.state?.champSelect?.myChampionId ?? 0 } : null; renderPage(); break;
    case 'bench': e.stopPropagation(); toast(await call('benchSwap', { championId: c })); break;
    case 'mmode': S.modal.mode = v; S.runeIdx = 0; renderModal(); break;
    case 'cmode': S.champMode = v; S.runeIdx = 0; renderPage(); break;
    case 'tmode': S.tierMode = v; renderPage(); break;
    case 'mpos': S.modal.pos = v; S.runeIdx = 0; renderModal(); break;
    case 'closemodal': closeModal(); break;
    case 'runeidx': S.runeIdx = Number(v); if (el.closest('#modal')) renderModal(); else renderPage(); break;
    case 'runes': S.runePick[c] = el.dataset.k; toast(await call('pickRunes', { championId: c, position: p, key: el.dataset.k, import: true })); renderPage(); break;
    case 'pickrunes': {
      S.runePick[c] = el.dataset.k;
      renderPage();
      const msg = await call('pickRunes', { championId: c, position: p, key: el.dataset.k, import: false });
      if (msg) toast(msg);
      break;
    }
    case 'itemset': toast(await call('importItemSet', { championId: c, position: p })); break;
    case 'spells': toast(await call('applySpells', { championId: c, position: p, index: 0 })); break;
    case 'opgg': {
      const key = (S.champs[c]?.key ?? '').toLowerCase();
      const m = el.dataset.m;
      call('openExternal', { url: m && m !== 'classic' && MODE_SLUG[m] ? `https://op.gg/pt/lol/modes/${MODE_SLUG[m]}/${key}/build` : `https://op.gg/pt/lol/champions/${key}/build/${p.toLowerCase()}` });
      break;
    }
    case 'github': e.preventDefault(); call('openExternal', { url: 'https://github.com/devsilvver' }); break;
    case 'tpos': S.tierPos = v; renderPage(); break;
    case 'openchamp': S.champSel = c; S.champPos = p || null; S.champMode = el.dataset.m || (p ? 'classic' : S.champMode); S.runeIdx = 0; go('champs'); break;
    case 'gotft': go('tft'); break;
    case 'deck': S.deck = v; renderPage(); break;
    case 'decktab': S.deckTab = v; renderPage(); break;
    case 'tftretry': S.tft = null; renderPage(); break;
    case 'closechamp': S.champSel = null; S.champPos = null; S.focusSearch = true; renderPage(); break;
    case 'cpos': S.champPos = v; S.runeIdx = 0; renderPage(); break;
    case 'clearcache': await call('clearCache'); S.tier = null; S.tft = null; S.modeTier = {}; S.builds = {}; toast('Dados do meta serão baixados de novo.'); renderPage(); break;
  }
});

init().catch((e) => { $('#main').innerHTML = emptyState('Erro ao iniciar', esc(e.message)); });
