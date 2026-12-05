var CATS = [];
var CAT_ICON = { 'طعام': '🍽️', 'مواصلات': '🚌', 'فواتير': '🧾', 'صحة': '💊', 'ترفيه': '🎮', 'ملابس': '👕', 'تعليم': '📚', 'أخرى': '📌' };
var COL = ['#1d4ed8', '#0ea5e9', '#4338ca', '#38bdf8', '#7c3aed', '#1d4ed8', '#6366f1', '#64748b'];
var D = { income: 0, baseIncome: 0, savePct: 20, currency: 'جنيه', expenses: [], fixed: [], budgets: [], incomeEntries: [], members: [] };
var HISTORY = [], timer, editId = null, catSel = 'طعام';
var editingCat = null, catMenuFor = null, suppressUntil = 0, lpTimer = null, lpStart = null, lpFired = false;
var mode = 'login'; // login | register | forgot | reset | 2fa
var resetToken = '', googleOn = false, hadSession = false, justVerified = false;
var twoFactorOn = false, tfaState = 'off', toastTimer;
var LOC = {};
var LANG = (function () {
  try {
    var s = localStorage.getItem('masrofy.lang');
    if (s === 'ar' || s === 'en') return s;
  } catch (e) {}
  return (navigator.language || '').toLowerCase().indexOf('en') === 0 ? 'en' : 'ar';
})();

function $(i) { return document.getElementById(i) }
function setHidden(id, v) { var el = $(id); if (el) el.hidden = v }
function esc(t) { var d = document.createElement('div'); d.textContent = t == null ? '' : String(t); return d.innerHTML }
function has(k) { return LOC[k] != null }
function t(k, a) {
  var s = LOC[k];
  if (s == null) return k;
  if (a != null) {
    var args = Array.isArray(a) ? a : [a];
    for (var i = 0; i < args.length; i++) s = s.split('{' + i + '}').join(String(args[i]));
  }
  return s;
}
function tCat(c) { return has('cat.' + c) ? LOC['cat.' + c] : c }
function curLabel(c) { return has('cur.' + c) ? LOC['cur.' + c] : c }
function fmt(n) { return Math.round(n).toLocaleString(LANG === 'ar' ? 'ar-EG' : 'en-US') }
function money(n) { return fmt(n) + ' ' + curLabel(D.currency) }
function today() { var d = new Date(); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0') }
function M() { return $('month').value || today().slice(0, 7) }
function icon(c) { return CAT_ICON[c] || '📌' }
function catColor(c) { var i = CATS.indexOf(c); return COL[i >= 0 ? i : COL.length - 1] }

function loadLoc() {
  return fetch('/locales/' + LANG + '.json')
    .then(function (r) { if (!r.ok) throw new Error('loc'); return r.json() })
    .then(function (j) {
      LOC = j;
      try { localStorage.setItem('masrofy.loc.' + LANG, JSON.stringify(j)) } catch (e) {}
    })
    .catch(function () {
      try {
        var s = localStorage.getItem('masrofy.loc.' + LANG);
        if (s) LOC = JSON.parse(s);
      } catch (e) {}
      if (!LOC || !Object.keys(LOC).length) throw new Error('loc');
    });
}

function setLangCookie() {
  document.cookie = 'masrofy.lang=' + LANG + ';path=/;max-age=31536000;samesite=lax';
}

function applyStatic() {
  document.documentElement.lang = LANG;
  document.documentElement.dir = LANG === 'ar' ? 'rtl' : 'ltr';
  if (has('app.title')) document.title = LOC['app.title'];
  var md = document.querySelector('meta[name="description"]');
  if (md && has('app.desc')) md.content = LOC['app.desc'];

  var els = document.querySelectorAll('[data-i18n]'), i, k;
  for (i = 0; i < els.length; i++) { k = els[i].getAttribute('data-i18n'); if (has(k)) els[i].textContent = LOC[k]; }
  els = document.querySelectorAll('[data-i18n-ph]');
  for (i = 0; i < els.length; i++) { k = els[i].getAttribute('data-i18n-ph'); if (has(k)) els[i].placeholder = LOC[k]; }
  els = document.querySelectorAll('[data-i18n-aria]');
  for (i = 0; i < els.length; i++) { k = els[i].getAttribute('data-i18n-aria'); if (has(k)) els[i].setAttribute('aria-label', LOC[k]); }
  els = document.querySelectorAll('[data-i18n-title]');
  for (i = 0; i < els.length; i++) { k = els[i].getAttribute('data-i18n-title'); if (has(k)) els[i].title = LOC[k]; }

  els = document.querySelectorAll('.langToggle');
  for (i = 0; i < els.length; i++) els[i].textContent = LANG === 'ar' ? 'EN' : 'ع';

  $('expFormTitle').textContent = editId ? t('form.edit') : t('form.addExpense');
  $('eadd').textContent = editId ? t('form.saveEdit') : t('form.add');
  updateLoginTexts();
  renderTfa();
}

function updateLoginTexts() {
  var m = mode;
  $('ltitle').textContent =
    m === 'register' ? t('login.new') :
    m === 'forgot' ? t('login.forgotTitle') :
    m === 'reset' ? t('login.resetTitle') :
    m === '2fa' ? t('login.2faTitle') : t('login.welcome');
  $('lbtn').textContent =
    m === 'register' ? t('login.create') :
    m === 'forgot' ? t('login.forgotSend') :
    m === 'reset' ? t('login.resetSave') :
    m === '2fa' ? t('login.2faVerify') : t('login.signin');
  $('lswitch').textContent =
    m === 'login' ? t('login.noAccount') :
    m === '2fa' ? t('login.2faBack') : t('login.haveAccount');
  $('lswitch').parentElement.hidden = (m === 'reset');
  $('luField').hidden = (m === 'forgot' || m === 'reset' || m === '2fa');
  $('lpField').hidden = (m === 'forgot' || m === '2fa');
  $('lemailField').hidden = !(m === 'register' || m === 'forgot');
  setHidden('lp2Field', m !== 'reset');
  setHidden('l2faField', m !== '2fa');
  setHidden('lforgotRow', m !== 'login');
  setHidden('oauthBox', !(googleOn && m === 'login'));
  $('lp').autocomplete = (m === 'register' || m === 'reset') ? 'new-password' : 'current-password';
  $('lpLabel').textContent = (m === 'reset') ? t('settings.pw.new') : t('login.password');
}

function showLerr(msg, ok) {
  var el = $('lerr');
  el.textContent = msg || '';
  el.className = ok ? 'ok' : '';
}

function toast(msg) {
  var el = $('toast');
  el.textContent = msg;
  el.hidden = false;
  clearTimeout(toastTimer);
  toastTimer = setTimeout(function () { el.hidden = true }, 3500);
}

function showVerify() { $('verify').hidden = false; $('login').hidden = true }
function hideVerify() { $('verify').hidden = true }

function afterLogin() {
  $('login').hidden = true;
  hideVerify();
  showLerr('');
  $('lp').value = ''; $('lp2').value = ''; $('l2fa').value = ''; $('lemail').value = '';
  mode = 'login';
  updateLoginTexts();
  load().then(function () {
    if (justVerified) { justVerified = false; hideVerify(); toast(t('verify.success')) }
  }).catch(function () {});
}

function setLang(l) {
  LANG = l;
  try { localStorage.setItem('masrofy.lang', l) } catch (e) {}
  setLangCookie();
  loadLoc().then(function () {
    applyStatic();
    renderChips();
    if ($('login').hidden) render();
  }).catch(function () {});
}

async function api(p, o) {
  var r = await fetch('/api' + p, Object.assign({ headers: { 'Content-Type': 'application/json' } }, o || {}));
  if (r.status === 401) {
    $('login').hidden = false;
    hideVerify();
    if (hadSession) { hadSession = false; showLerr(t('session.expired')) }
    throw new Error('401');
  }
  if (!r.ok) {
    var j = null; try { j = await r.json() } catch (e) {}
    if (r.status === 403 && j && j.code === 'err.emailNotVerified') {
      showVerify();
      var ve = new Error((j.title) || t('err.emailNotVerified'));
      ve.status = 403; throw ve;
    }
    var err = new Error((j && j.title) || t('api.error')); err.status = r.status; throw err;
  }
  var txt = await r.text(); return txt ? JSON.parse(txt) : null;
}
function post(p, body) { return api(p, { method: 'POST', body: JSON.stringify(body || {}) }) }
function put(p, body) { return api(p, { method: 'PUT', body: JSON.stringify(body || {}) }) }

async function load() {
  D = await api('/data?month=' + M());
  hadSession = true;
  syncCats();
  api('/me').then(function (me) {
    $('pwSec').hidden = !!me.external;
    $('userName').textContent = me.username || '';
    $('userName').hidden = !me.username;
    twoFactorOn = !!me.twoFactor;
    renderTfa();
    if (me.email && me.emailVerified) {
      $('gmailStatus').textContent = me.email;
      $('gmailLink').textContent = t('settings.gmail.relink');
    } else {
      $('gmailStatus').textContent = t('settings.gmail.none');
      $('gmailLink').textContent = t('settings.gmail.link');
    }
    if (me.email && !me.emailVerified) showVerify();
    else if (!justVerified) hideVerify();
  }).catch(function () {});
  $('income').value = D.baseIncome || '';
  $('pct').value = D.savePct;
  if (D.currency) $('currency').value = D.currency;
  render();
  loadHistory().catch(function () {});
  loadFamily().catch(function () {});
}
async function loadHistory() { HISTORY = await api('/history?months=6'); renderChart() }
async function loadFamily() { renderFamily(await api('/family')) }

function saveSettings() {
  clearTimeout(timer);
  timer = setTimeout(function () {
    put('/settings', { income: D.baseIncome, savePct: D.savePct, currency: $('currency').value })
      .catch(function (e) { $('setErr').textContent = e.message || t('settings.saveError') });
  }, 500);
}

/* ---------- render ---------- */
function render() {
  var m = M(), parts = m.split('-'), Y = +parts[0], Mo = +parts[1];
  var dim = new Date(Y, Mo, 0).getDate(), t0 = today(), cur = t0.slice(0, 7);
  var spent = D.expenses.reduce(function (a, e) { return a + e.amount }, 0);
  var fTotal = D.fixed.reduce(function (a, f) { return a + f.amount }, 0);
  var fPaid = D.fixed.reduce(function (a, f) { return a + (f.paid ? f.amount : 0) }, 0);
  var target = D.income * D.savePct / 100;
  var free = D.income - target - fTotal - spent;
  var left = m === cur ? dim - (+t0.slice(8)) + 1 : (m > cur ? dim : 0);
  var daily = left > 0 ? free / left : 0;
  var projected = D.income - fTotal - spent;
  var usedPct = D.income > 0 ? Math.min(100, Math.round(((spent + fTotal) / D.income) * 100)) : 0;
  var overCats = (D.budgets || []).filter(function (b) { return b.spent > b.limit });
  var overSum = overCats.reduce(function (a, b) { return a + (b.spent - b.limit) }, 0);

  /* hero */
  $('heroCur').textContent = ' ' + curLabel(D.currency);
  $('heroLabel').textContent = free >= 0 ? t('hero.available') : t('hero.over');
  $('heroMain').firstChild.nodeValue = fmt(Math.abs(free));
  $('hero').style.opacity = free < 0 ? '.97' : '1';
  $('hSpent').textContent = fmt(spent + fTotal);
  $('hSaved').textContent = fmt(projected);
  $('hBar').style.width = usedPct + '%';
  $('hBarL').textContent = t('hero.pctSpent', usedPct);
  $('hDay').textContent = left > 0 ? t('hero.daysLeft', [left, money(Math.max(daily, 0))]) : t('hero.monthOver');
  $('hSaved').className = projected < target ? 'neg' : '';

  /* stats */
  var st = [
    [t('stats.income'), money(D.income), ''],
    [t('stats.fixed'), money(fTotal) + (fPaid ? ' · ' + t('stats.paid', fmt(fPaid)) : ''), ''],
    [t('stats.goal'), money(target), ''],
    [t('stats.expected'), money(projected), projected < target ? 'neg' : 'pos']
  ];
  if (overCats.length) st.push([t('stats.over'), money(overSum), 'neg']);
  $('stats').innerHTML = st.map(function (s) {
    return '<div class="stat"><small>' + esc(s[0]) + '</small><b class="' + s[2] + '">' + s[1] + '</b></div>'
  }).join('');

  /* tip */
  var tipEl = $('tip');
  tipEl.className = 'tip';
  var tipText, tipIco = '💡';
  if (!D.baseIncome && !D.income) { tipText = t('tip.start'); }
  else if (free < 0) { tipEl.className += ' bad'; tipIco = '⚠️'; tipText = t('tip.over', money(-free)); }
  else if (overCats.length) {
    tipEl.className += ' warn'; tipIco = '🔔';
    tipText = t('tip.catOver', overCats.map(function (b) { return tCat(b.cat) }).join(LANG === 'ar' ? '، ' : ', '), money(overSum));
  }
  else if (left > 0) { tipText = t('tip.daily', money(Math.max(daily, 0))); }
  else { tipText = t('tip.monthEnd', money(projected)); }
  $('tipText').textContent = tipText;
  tipEl.querySelector('.t-ico').textContent = tipIco;

  renderCats(spent);
  renderBudgets();
  renderFixed();
  renderIncomeEntries();
  renderExpenses();
  renderChart();

  /* greeting */
  var h = new Date().getHours();
  $('greeting').textContent = t(h < 12 ? 'greet.morning' : (h < 18 ? 'greet.afternoon' : 'greet.evening'));
}

function renderCats(spent) {
  var tot = {};
  D.expenses.forEach(function (e) { tot[e.cat] = (tot[e.cat] || 0) + e.amount });
  var keys = Object.keys(tot).sort(function (a, b) { return tot[b] - tot[a] });
  $('catsHint').textContent = keys.length ? fmt(spent) + ' ' + curLabel(D.currency) : '';
  $('cats').innerHTML = keys.length ? keys.map(function (k) {
    var p = spent ? tot[k] / spent * 100 : 0;
    var b = (D.budgets || []).filter(function (x) { return x.cat === k })[0];
    var over = b && tot[k] > b.limit;
    return '<div class="cat"><div class="c-top">' +
      '<span><i class="c-dot" style="background:' + catColor(k) + '"></i>' + esc(tCat(k)) +
      (over ? ' <span class="badge">' + esc(t('cats.over')) + '</span>' : '') + '</span>' +
      '<span>' + money(tot[k]) + ' · ' + Math.round(p) + '%</span></div>' +
      '<div class="bar"><i style="width:' + p + '%;background:' + catColor(k) + '"></i></div></div>';
  }).join('') : '<div class="empty">' + esc(t('cats.empty')) + '</div>';
}

function budgetCats() {
  var seen = {}, out = [];
  CATS.forEach(function (c) { seen[c] = 1; out.push(c) });
  D.expenses.forEach(function (e) { if (!seen[e.cat]) { seen[e.cat] = 1; out.push(e.cat) } });
  (D.budgets || []).forEach(function (b) { if (!seen[b.cat]) { seen[b.cat] = 1; out.push(b.cat) } });
  return out;
}

function renderBudgets() {
  $('budgetRows').innerHTML = budgetCats().map(function (c) {
    var b = (D.budgets || []).filter(function (x) { return x.cat === c })[0] || { limit: 0, spent: 0 };
    var over = b.limit > 0 && b.spent > b.limit;
    return '<div class="budget-cell' + (over ? ' over' : '') + '">' +
      '<label for="bg_' + esc(c) + '"><span>' + icon(c) + ' ' + esc(tCat(c)) + '</span>' +
      (over ? '<span class="badge">' + esc(t('budgets.over')) + '</span>' : '') + '</label>' +
      '<input type="number" id="bg_' + esc(c) + '" data-bcat="' + esc(c) + '" min="0" inputmode="decimal" value="' +
      (b.limit > 0 ? b.limit : '') + '" placeholder="' + esc(t('budgets.noLimit')) + '" aria-label="' + esc(t('budgets.limitAria', tCat(c))) + '">' +
      (b.spent > 0 ? '<div class="spent">' + esc(t('budgets.spent', fmt(b.spent))) + '</div>' : '') +
      '</div>';
  }).join('');
}

function renderFixed() {
  $('fixedList').innerHTML = D.fixed.length ? D.fixed.map(function (f) {
    var who = f.user && D.members && D.members.length > 1 ? '<small>' + esc(f.user) + '</small>' : '';
    return '<div class="item" style="animation:none">' +
      '<div class="ico" style="background:var(--warn-l);color:var(--warn)">📅</div>' +
      '<div class="g"><b>' + esc(f.name) + '</b><small>' + esc(t('fixed.dayOf', f.day || '—')) + '</small>' + who + '</div>' +
      '<span class="amt">' + money(f.amount) + '</span>' +
      '<input type="checkbox" data-pay="' + f.id + '"' + (f.paid ? ' checked' : '') +
      ' aria-label="' + esc(t('fixed.payAria', f.name)) + '" style="width:20px;height:20px;accent-color:var(--ac)">' +
      '<div class="acts"><button class="btn danger" data-fdel="' + f.id + '" aria-label="' + esc(t('fixed.deleteAria', f.name)) + '">' + esc(t('expenses.deleteAria')) + '</button></div></div>';
  }).join('') : '<div class="empty">' + esc(t('fixed.empty')) + '</div>';
}

function renderIncomeEntries() {
  $('incomeList').innerHTML = D.incomeEntries.length ? D.incomeEntries.map(function (i) {
    var who = i.user && D.members && D.members.length > 1 ? '<small>' + esc(i.user) + '</small>' : '';
    return '<div class="item" style="animation:none">' +
      '<div class="ico" style="background:var(--ac-l);color:var(--ac-ink)">💵</div>' +
      '<div class="g"><b>' + esc(i.note || t('income.noteDefault')) + '</b><small>' + esc(i.date) + '</small>' + who + '</div>' +
      '<span class="amt pos">+' + money(i.amount) + '</span>' +
      '<div class="acts"><button class="btn danger" data-idel="' + i.id + '" aria-label="' + esc(t('income.deleteAria')) + '">' + esc(t('expenses.deleteAria')) + '</button></div></div>';
  }).join('') : '<div class="empty">' + esc(t('income.empty')) + '</div>';
}

function filteredExpenses() {
  var q = ($('q').value || '').trim().toLowerCase();
  if (!q) return D.expenses;
  return D.expenses.filter(function (e) {
    return (e.cat + ' ' + tCat(e.cat) + ' ' + e.note + ' ' + e.date + ' ' + (e.user || '')).toLowerCase().indexOf(q) >= 0;
  });
}

function renderExpenses() {
  var list = filteredExpenses();
  $('expCount').textContent = list.length + (list.length !== D.expenses.length ? '/' + D.expenses.length : '');
  $('list').innerHTML = list.length ? list.map(function (e) {
    var who = e.user && D.members && D.members.length > 1 ? '<small>' + esc(e.user) + '</small>' : '';
    return '<div class="item">' +
      '<div class="ico" style="background:' + catColor(e.cat) + '1a;color:' + catColor(e.cat) + '">' + icon(e.cat) + '</div>' +
      '<div class="g"><b>' + esc(tCat(e.cat)) + (e.note ? ' — ' + esc(e.note) : '') + '</b>' +
      '<small>' + esc(e.date) + '</small>' + who + '</div>' +
      '<span class="amt">' + money(e.amount) + '</span>' +
      '<div class="acts">' +
      '<button class="btn ghost sm" data-eedit="' + e.id + '" aria-label="' + esc(t('expenses.editAria')) + '">✏️</button>' +
      '<button class="btn danger" data-edel="' + e.id + '" aria-label="' + esc(t('expenses.deleteAria')) + '">✕</button>' +
      '</div></div>';
  }).join('') : '<div class="empty">' + esc(D.expenses.length ? t('expenses.noResults') : t('expenses.empty')) + '</div>';
}

function renderChart() {
  if (!HISTORY.length) { $('chart').innerHTML = ''; return }
  var max = 1;
  HISTORY.forEach(function (h) { max = Math.max(max, h.income, h.spent + h.fixedTotal) });
  var nowM = today().slice(0, 7);
  $('chart').innerHTML = HISTORY.map(function (h) {
    var total = h.spent + h.fixedTotal;
    var sp = Math.max(3, Math.round(total / max * 100));
    var inc = Math.max(3, Math.round(h.income / max * 100));
    var over = total > h.income;
    var label = h.month.slice(5) + '/' + h.month.slice(2, 4);
    return '<div class="col' + (h.month === nowM ? ' now' : '') + '"><div class="bars">' +
      '<div class="b inc" style="height:' + inc + '%" title="' + esc(t('chart.incomeTitle', money(h.income))) + '"></div>' +
      '<div class="b sp' + (over ? ' over' : '') + '" style="height:' + sp + '%" title="' + esc(t('chart.spentTitle', money(total))) + '"></div>' +
      '</div><small>' + esc(label) + '</small></div>';
  }).join('');
}

function renderFamily(f) {
  if (!f) { $('famNone').hidden = false; $('famYes').hidden = true; return }
  $('famNone').hidden = true; $('famYes').hidden = false;
  $('famTitle').textContent = f.name;
  $('famCodeOut').textContent = f.code;
  $('famMembers').innerHTML = f.members.map(function (m) { return '<span class="member">' + esc(m) + '</span>' }).join('');
}

function renderChips() {
  var html = CATS.map(function (c) {
    return '<button type="button" class="chip' + (c === catSel ? ' on' : '') + '" data-chip="' + esc(c) + '" role="option" aria-selected="' + (c === catSel) + '">' +
      '<span class="dot" style="background:' + catColor(c) + '"></span>' + esc(tCat(c)) + '</button>';
  }).join('');
  html += '<button type="button" class="chip chip-add" id="catAdd" aria-label="' + esc(t('cats.new')) + '" title="' + esc(t('cats.new')) + '">＋</button>';
  $('catChips').innerHTML = html;
  $('ecat').value = catSel;
}

function syncCats() {
  CATS = (D.categories || []).slice();
  if (CATS.indexOf(catSel) < 0) catSel = CATS[0] || '';
  renderChips();
}

/* Options menu: long-press on touch, right-click on desktop */
function openCatMenu(name, x, y) {
  if (!name) return;
  try {
    var sel = window.getSelection && window.getSelection();
    if (sel && sel.rangeCount) sel.removeAllRanges();
  } catch (e) {}
  catMenuFor = name;
  var m = $('catMenu'), back = $('catMenuBack');
  m.hidden = false; back.hidden = false;
  m.style.left = '0px'; m.style.top = '0px';
  var r = m.getBoundingClientRect();
  var pad = 8;
  var bottomReserve = window.innerWidth <= 600 ? 84 : pad;
  var left = Math.min(Math.max(x - r.width / 2, pad), window.innerWidth - r.width - pad);
  var top = y + 10;
  if (top + r.height > window.innerHeight - bottomReserve) top = y - r.height - 24;
  if (top < pad) top = pad;
  m.style.left = Math.max(left, pad) + 'px';
  m.style.top = top + 'px';
}
function closeCatMenu() {
  if (!catMenuFor) return;
  catMenuFor = null;
  $('catMenu').hidden = true;
  $('catMenuBack').hidden = true;
}

function openCatAdd() {
  editingCat = null;
  $('catAddRow').hidden = false;
  $('catErr').textContent = '';
  $('catNew').value = '';
  $('catAddSave').textContent = t('form.add');
  $('catNew').focus();
}
function closeCatAdd() {
  $('catAddRow').hidden = true;
  $('catErr').textContent = '';
  editingCat = null;
  $('catAddSave').textContent = t('form.add');
}
function startEditCat(name) {
  closeCatMenu();
  editingCat = name;
  $('catAddRow').hidden = false;
  $('catErr').textContent = '';
  var inp = $('catNew');
  inp.value = name;
  $('catAddSave').textContent = t('form.save');
  inp.focus();
  inp.select();
}
async function saveCat() {
  var name = ($('catNew').value || '').trim();
  if (!name) { $('catNew').focus(); return }
  var old = editingCat;
  if (name !== old && CATS.indexOf(name) >= 0) { $('catErr').textContent = t('err.dupCat'); return }
  try {
    if (old) {
      if (name !== old) {
        await put('/categories', { name: old, newName: name });
        var i = CATS.indexOf(old);
        if (i >= 0) CATS[i] = name;
        if (catSel === old) catSel = name;
      }
      closeCatAdd();
      renderChips();
      await load();
    } else {
      await post('/categories', { name: name });
      CATS.push(name); catSel = name;
      closeCatAdd();
      renderChips();
    }
  } catch (e) { $('catErr').textContent = e.message || t('api.error') }
}
async function removeCat(name) {
  try {
    await api('/categories?name=' + encodeURIComponent(name), { method: 'DELETE' });
    var i = CATS.indexOf(name);
    if (i >= 0) CATS.splice(i, 1);
    if (catSel === name) catSel = CATS[0] || '';
    renderChips();
    await load();
  } catch (e) { $('catErr').textContent = e.message || t('api.error') }
}

function cancelEdit() {
  editId = null;
  $('expFormTitle').textContent = t('form.addExpense');
  $('eadd').textContent = t('form.add');
  $('ecancel').hidden = true;
  catSel = CATS[0] || ''; renderChips();
}

/* ---------- events ---------- */
$('month').onchange = load;
$('income').oninput = function () {
  D.baseIncome = Math.max(+this.value || 0, 0);
  D.income = D.baseIncome + (D.incomeEntries || []).reduce(function (a, i) { return a + i.amount }, 0);
  render(); saveSettings();
};
$('pct').oninput = function () { D.savePct = Math.min(Math.max(Math.round(+this.value) || 0, 0), 100); render(); saveSettings() };
$('currency').onchange = function () { D.currency = this.value; render(); saveSettings() };
$('q').oninput = renderExpenses;

$('catChips').addEventListener('click', function (ev) {
  if (Date.now() < suppressUntil) return;
  if (ev.target.closest('#catAdd')) { openCatAdd(); return }
  var t2 = ev.target.closest('[data-chip]');
  if (!t2) return;
  catSel = t2.dataset.chip;
  renderChips();
});

/* Long-press (touch) opens the options menu; right-click does the same */
function cancelLongPress(ev) {
  clearTimeout(lpTimer); lpTimer = null; lpStart = null;
  if (lpFired && (!ev || ev.type !== 'pointerleave')) {
    lpFired = false;
    suppressUntil = Date.now() + 400;
  }
}
$('catChips').addEventListener('pointerdown', function (ev) {
  if (ev.button !== undefined && ev.button !== 0) return;
  var chip = ev.target.closest('[data-chip]');
  if (!chip) return;
  clearTimeout(lpTimer); lpTimer = null; lpStart = null;
  lpFired = false;
  lpStart = { x: ev.clientX, y: ev.clientY };
  lpTimer = setTimeout(function () {
    lpTimer = null;
    lpFired = true;
    suppressUntil = Date.now() + 800;
    var r = chip.getBoundingClientRect();
    openCatMenu(chip.dataset.chip, r.left + r.width / 2, r.bottom);
    try { if (navigator.vibrate) navigator.vibrate(12) } catch (e) {}
  }, 500);
});
$('catChips').addEventListener('pointermove', function (ev) {
  if (!lpTimer || !lpStart) return;
  if (Math.abs(ev.clientX - lpStart.x) > 10 || Math.abs(ev.clientY - lpStart.y) > 10) cancelLongPress();
});
$('catChips').addEventListener('pointerleave', cancelLongPress);
['pointerup', 'pointercancel'].forEach(function (n) {
  document.addEventListener(n, cancelLongPress);
});
window.addEventListener('scroll', function () { cancelLongPress(); closeCatMenu() }, { passive: true });

$('catChips').addEventListener('selectstart', function (ev) { ev.preventDefault() });
$('catChips').addEventListener('contextmenu', function (ev) {
  ev.preventDefault();
  var chip = ev.target.closest('[data-chip]');
  if (!chip) return;
  var fromTouch = !!lpTimer;
  clearTimeout(lpTimer); lpTimer = null; lpStart = null;
  lpFired = fromTouch;
  if (fromTouch) suppressUntil = Date.now() + 800;
  openCatMenu(chip.dataset.chip, ev.clientX, ev.clientY);
});

['contextmenu', 'selectstart'].forEach(function (n) {
  $('catMenuBack').addEventListener(n, function (ev) { ev.preventDefault() });
  $('catMenu').addEventListener(n, function (ev) { ev.preventDefault() });
});
$('catMenu').addEventListener('click', function (ev) {
  var btn = ev.target.closest('[data-catact]');
  if (!btn || !catMenuFor) return;
  var act = btn.dataset.catact, name = catMenuFor;
  closeCatMenu();
  if (act === 'edit') startEditCat(name);
  else if (act === 'delete') removeCat(name);
});
$('catMenuBack').addEventListener('click', function () {
  if (Date.now() < suppressUntil) return;
  closeCatMenu();
});
document.addEventListener('keydown', function (ev) { if (ev.key === 'Escape') closeCatMenu() });
$('catAddSave').onclick = saveCat;
$('catAddCancel').onclick = closeCatAdd;
$('catNew').addEventListener('keydown', function (ev) {
  if (ev.key === 'Enter') { ev.preventDefault(); saveCat() }
  else if (ev.key === 'Escape') closeCatAdd();
});

$('eadd').onclick = async function () {
  if (!$('ecat').value) { openCatAdd(); return }
  var a = +$('eamt').value;
  if (!(a > 0)) { $('eamt').focus(); $('eamt').style.borderColor = 'var(--bad)'; setTimeout(function(){ $('eamt').style.borderColor = '' }, 900); return }
  var body = { amount: a, cat: $('ecat').value, date: $('edate').value || today(), note: $('enote').value };
  try {
    if (editId) { await put('/expenses/' + editId, body); cancelEdit() }
    else await post('/expenses', body);
    $('eamt').value = ''; $('enote').value = '';
    $('eamt').style.borderColor = '';
    await load();
    $('eamt').focus();
  } catch (e) { alert(e.message) }
};
$('ecancel').onclick = function () { cancelEdit(); $('eamt').value = ''; $('enote').value = '' };

$('fadd').onclick = async function () {
  var a = +$('famt').value, n = $('fname').value.trim();
  if (!n || !(a > 0)) return;
  try {
    await post('/fixed', { name: n, amount: a, day: Math.round(+$('fday').value) || 0 });
    $('fname').value = ''; $('famt').value = ''; $('fday').value = '';
    await load();
  } catch (e) { alert(e.message) }
};

$('iAdd').onclick = async function () {
  var a = +$('iAmt').value;
  if (!(a > 0)) { $('iAmt').focus(); return }
  try {
    await post('/income', { amount: a, date: $('iDate').value || today(), note: $('iNote').value });
    $('iAmt').value = ''; $('iNote').value = '';
    await load();
  } catch (e) { alert(e.message) }
};

$('bSave').onclick = async function () {
  var rows = [].slice.call(document.querySelectorAll('[data-bcat]'));
  var payload = [];
  for (var i = 0; i < rows.length; i++) {
    var v = +rows[i].value;
    if (rows[i].value !== '' && v > 0) payload.push({ cat: rows[i].dataset.bcat, limit: v });
  }
  try {
    await put('/budgets', payload);
    $('bMsg').className = 'ok-msg'; $('bMsg').textContent = t('budgets.saved');
    setTimeout(function () { $('bMsg').textContent = '' }, 2500);
    await load();
  } catch (e) { $('bMsg').className = 'err'; $('bMsg').textContent = e.message }
};
$('bClear').onclick = async function () {
  try {
    await put('/budgets', []);
    $('bMsg').className = 'ok-msg'; $('bMsg').textContent = t('budgets.cleared');
    await load();
  } catch (e) { $('bMsg').className = 'err'; $('bMsg').textContent = e.message }
};

$('pwSave').onclick = async function () {
  var n1 = $('pwNew').value, n2 = $('pwNew2').value;
  if (n1 !== n2) { $('pwMsg').className = 'err'; $('pwMsg').textContent = t('settings.pw.mismatch'); return }
  try {
    await post('/password', { oldPassword: $('pwOld').value, newPassword: n1 });
    $('pwMsg').className = 'ok-msg'; $('pwMsg').textContent = t('settings.pw.done');
    $('pwOld').value = $('pwNew').value = $('pwNew2').value = '';
  } catch (e) { $('pwMsg').className = 'err'; $('pwMsg').textContent = e.message }
};

$('famCreate').onclick = async function () {
  try { renderFamily(await post('/family', { name: $('famName').value })); $('famMsg').textContent = ''; await load() }
  catch (e) { $('famMsg').textContent = e.message }
};
$('famJoin').onclick = async function () {
  try { renderFamily(await post('/family/join', { code: $('famCode').value })); $('famMsg').textContent = ''; await load() }
  catch (e) { $('famMsg').textContent = e.message }
};
$('famLeave').onclick = async function () {
  try { await post('/family/leave'); renderFamily(null); await load() }
  catch (e) { $('famMsg').textContent = e.message }
};
$('famCopy').onclick = async function () {
  try { await navigator.clipboard.writeText($('famCodeOut').textContent); $('famMsg').className = 'ok-msg'; $('famMsg').textContent = t('settings.fam.copied') }
  catch (e) { $('famMsg').className = 'err'; $('famMsg').textContent = t('settings.fam.copyManual', $('famCodeOut').textContent) }
};

function download(blob, name) {
  var a = document.createElement('a');
  a.href = URL.createObjectURL(blob); a.download = name;
  document.body.appendChild(a); a.click();
  setTimeout(function () { URL.revokeObjectURL(a.href); a.remove() }, 1000);
}
$('xCsv').onclick = function () {
  var rows = [['date', 'category', 'amount', 'note', 'user']];
  D.expenses.forEach(function (e) { rows.push([e.date, e.cat, e.amount, e.note, e.user || '']) });
  var csv = '\uFEFF' + rows.map(function (r) {
    return r.map(function (c) { return '"' + String(c).replace(/"/g, '""') + '"' }).join(',');
  }).join('\r\n');
  download(new Blob([csv], { type: 'text/csv;charset=utf-8' }), 'masrofy-' + M() + '.csv');
};
$('xJson').onclick = function () {
  download(new Blob([JSON.stringify({ month: M(), data: D, history: HISTORY }, null, 2)], { type: 'application/json' }),
    'masrofy-' + M() + '.json');
};

document.addEventListener('click', async function (ev) {
  var el = ev.target;
  if (!el.dataset) return;
  if (el.dataset.edel) {
    if (!confirm(t('expenses.deleteAsk'))) return;
    await api('/expenses/' + el.dataset.edel, { method: 'DELETE' });
    if (editId === +el.dataset.edel) cancelEdit();
    await load();
  }
  if (el.dataset.fdel) {
    if (!confirm(t('fixed.deleteAsk'))) return;
    await api('/fixed/' + el.dataset.fdel, { method: 'DELETE' });
    await load();
  }
  if (el.dataset.idel) {
    if (!confirm(t('income.deleteAsk'))) return;
    await api('/income/' + el.dataset.idel, { method: 'DELETE' });
    await load();
  }
  if (el.dataset.eedit) {
    var id = +el.dataset.eedit;
    var e = D.expenses.filter(function (x) { return x.id === id })[0];
    if (!e) return;
    editId = id;
    $('expFormTitle').textContent = t('form.edit');
    $('eadd').textContent = t('form.saveEdit');
    $('ecancel').hidden = false;
    $('eamt').value = e.amount;
    catSel = e.cat;
    if (CATS.indexOf(e.cat) < 0) CATS.push(e.cat);
    renderChips();
    $('edate').value = e.date;
    $('enote').value = e.note || '';
    $('add').scrollIntoView({ block: 'start', behavior: 'smooth' });
    setTimeout(function () { $('eamt').focus() }, 350);
  }
});
document.addEventListener('change', async function (ev) {
  var el = ev.target;
  if (el.dataset && el.dataset.pay) {
    await post('/fixed/' + el.dataset.pay + '/pay?month=' + M() + '&paid=' + el.checked);
    await load();
  }
});

/* login */
$('lswitch').onclick = function (e) {
  e.preventDefault();
  if (mode === '2fa') mode = 'login';
  else mode = mode === 'register' ? 'login' : 'register';
  showLerr('');
  updateLoginTexts();
  (mode === '2fa' ? $('l2fa') : (mode === 'register' ? $('lu') : $('lu'))).focus();
};
$('lforgot').onclick = function (e) {
  e.preventDefault();
  mode = 'forgot';
  showLerr('');
  updateLoginTexts();
  $('lemail').focus();
};
$('lbtn').onclick = async function () {
  var m = mode;
  $('lbtn').disabled = true;
  try {
    if (m === 'forgot') {
      var rf = await fetch('/api/forgot-password', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: $('lemail').value })
      });
      if (rf.ok) { showLerr(t('login.forgotSent'), true); return }
      var jf = null; try { jf = await rf.json() } catch (e) {}
      showLerr(rf.status === 429 ? t('login.rateLimit') : (jf && jf.title) || t('login.genericError'));
      return;
    }
    if (m === 'reset') {
      if ($('lp').value !== $('lp2').value) { showLerr(t('settings.pw.mismatch')); return }
      var rr = await fetch('/api/reset-password', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ token: resetToken, password: $('lp').value })
      });
      if (rr.ok) {
        mode = 'login'; resetToken = '';
        updateLoginTexts();
        showLerr(t('login.resetDone'), true);
        $('lp').value = $('lp2').value = '';
        return;
      }
      var jr = null; try { jr = await rr.json() } catch (e) {}
      showLerr((jr && jr.title) || t('login.genericError'));
      return;
    }
    if (m === '2fa') {
      var rv = await fetch('/api/2fa/verify', {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code: $('l2fa').value })
      });
      if (rv.ok) { afterLogin(); return; }
      var jv = null; try { jv = await rv.json() } catch (e) {}
      showLerr(rv.status === 429 ? t('login.rateLimit') : (jv && jv.title) || t('login.genericError'));
      return;
    }
    var body = { username: $('lu').value, password: $('lp').value };
    if (m === 'register') body.email = $('lemail').value;
    var r = await fetch(m === 'register' ? '/api/register' : '/api/login', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body)
    });
    if (r.ok) {
      var txt = await r.text(), j = txt ? JSON.parse(txt) : null;
      if (j && j.twoFactor) {
        mode = '2fa';
        $('l2fa').value = '';
        updateLoginTexts();
        showLerr('');
        $('l2fa').focus();
        return;
      }
      afterLogin();
      return;
    }
    var je = null; try { je = await r.json() } catch (e) {}
    showLerr(r.status === 429 ? t('login.rateLimit') : (je && je.title) || t('login.genericError'));
  } catch (e) {
    showLerr(t('login.genericError'));
  } finally {
    $('lbtn').disabled = false;
  }
};
$('lp').onkeydown = function (e) { if (e.key === 'Enter') $('lbtn').click() };
$('l2fa').onkeydown = function (e) { if (e.key === 'Enter') $('lbtn').click() };
$('lp2').onkeydown = function (e) { if (e.key === 'Enter') $('lbtn').click() };
$('logout').onclick = async function () {
  await fetch('/api/logout', { method: 'POST' });
  hadSession = false;
  $('userName').hidden = true;
  hideVerify();
  mode = 'login';
  $('login').hidden = false;
  showLerr('');
  updateLoginTexts();
};

/* Google sign-in */
$('gbtn').onclick = function () {
  location.href = '/auth/google/login?returnUrl=' + encodeURIComponent('/');
};
function fetchGoogleStatus() {
  fetch('/auth/google/status').then(function (r) { return r.json() }).then(function (s) {
    if (s && s.enabled) { googleOn = true; updateLoginTexts() }
  }).catch(function () {});
}
$('gmailLink').onclick = function () {
  if (!googleOn) { $('gmailMsg').className = 'err'; $('gmailMsg').textContent = t('err.googleNotConfigured'); return }
  location.href = '/auth/google/login?link=true&returnUrl=' + encodeURIComponent(location.pathname);
};
function checkLoginError() {
  var p = new URLSearchParams(location.search);
  var err = p.get('loginError');
  var reset = p.get('resetToken');
  var ev = p.get('emailVerified');
  var ve = p.get('verifyError');
  var gl = p.get('gmailLinked');
  if (ev) justVerified = true;
  if (gl) {
    var gm = $('gmailMsg');
    gm.className = 'ok-msg';
    gm.textContent = t('settings.gmail.linked');
    if ($('login').hidden) {
      location.hash = '#settings';
      $('secSec').open = true;
      $('secSec').scrollIntoView({ block: 'start', behavior: 'smooth' });
    }
  }
  if (reset) {
    mode = 'reset'; resetToken = reset;
    $('login').hidden = false; hideVerify();
    updateLoginTexts();
  }
  if (err) {
    var key = err === 'google' ? 'err.googleAuth' : err;
    $('login').hidden = false;
    showLerr(has(key) ? t(key) : t('err.googleAuth'));
  }
  if (ve) {
    $('login').hidden = false;
    showLerr(t('verify.failed'));
  }
  if (err || reset || ve || ev || gl) history.replaceState(null, '', location.pathname);
}

/* email verification wall */
$('verifyResend').onclick = async function () {
  try {
    await post('/verify/resend');
    $('verifyMsg').className = 'ok-msg';
    $('verifyMsg').textContent = t('verify.sent');
  } catch (e) {
    $('verifyMsg').className = 'err';
    $('verifyMsg').textContent = e.message;
  }
};
$('verifyLogout').onclick = async function () {
  await fetch('/api/logout', { method: 'POST' });
  hadSession = false;
  hideVerify();
  mode = 'login';
  $('login').hidden = false;
  showLerr('');
  updateLoginTexts();
};

/* security: two-factor + sign out everywhere */
function renderTfa() {
  var st = $('tfaStatus');
  if (st) st.textContent = twoFactorOn ? t('settings.sec.on') : t('settings.sec.off');
  setHidden('tfaOff', twoFactorOn || tfaState === 'setup');
  setHidden('tfaSetup', tfaState !== 'setup');
  setHidden('tfaOn', !twoFactorOn);
}
function tfaMsg(msg, ok) {
  $('tfaMsg').className = ok ? 'ok-msg' : 'err';
  $('tfaMsg').textContent = msg || '';
}
$('tfaStart').onclick = async function () {
  try {
    var s = await post('/2fa/setup');
    $('tfaSecret').textContent = s.secret;
    var img = $('tfaQr');
    img.src = '/api/2fa/qr?t=' + Date.now();
    img.hidden = false;
    tfaState = 'setup';
    renderTfa();
    tfaMsg('');
    $('tfaCode').value = '';
    $('tfaCode').focus();
  } catch (e) { tfaMsg(e.message) }
};
$('tfaEnable').onclick = async function () {
  try {
    await post('/2fa/enable', { code: $('tfaCode').value });
    twoFactorOn = true; tfaState = 'on';
    $('tfaCode').value = '';
    $('tfaQr').hidden = true;
    renderTfa();
    tfaMsg(t('settings.sec.enabled'), true);
  } catch (e) { tfaMsg(e.message) }
};
$('tfaDisableBtn').onclick = async function () {
  try {
    await post('/2fa/disable', { code: $('tfaCode2').value });
    twoFactorOn = false; tfaState = 'off';
    $('tfaCode2').value = '';
    renderTfa();
    tfaMsg(t('settings.sec.disabled'), true);
  } catch (e) { tfaMsg(e.message) }
};
$('logoutAll').onclick = async function () {
  if (!confirm(t('settings.logoutAllHint'))) return;
  try {
    await post('/logout-all');
    hadSession = false;
    $('userName').hidden = true;
    hideVerify();
    mode = 'login';
    $('login').hidden = false;
    showLerr(t('session.expired'), true);
    updateLoginTexts();
    window.scrollTo(0, 0);
  } catch (e) {}
};

/* language toggle */
[].slice.call(document.querySelectorAll('.langToggle')).forEach(function (b) {
  b.addEventListener('click', function () { setLang(LANG === 'ar' ? 'en' : 'ar') });
});

/* FAB + nav */
$('fab').onclick = function () {
  $('add').scrollIntoView({ block: 'start', behavior: 'smooth' });
  setTimeout(function () { $('eamt').focus() }, 400);
};
[].slice.call(document.querySelectorAll('[data-nav]')).forEach(function (a) {
  a.addEventListener('click', function () {
    document.querySelectorAll('[data-nav]').forEach(function (x) { x.classList.remove('on') });
    a.classList.add('on');
  });
});

/* PWA */
if ('serviceWorker' in navigator && location.protocol !== 'file:') {
  var swHadController = !!navigator.serviceWorker.controller;
  navigator.serviceWorker.addEventListener('controllerchange', function () {
    // A newer service worker took over after a deploy: reload once to pick up fresh assets.
    if (swHadController) location.reload();
  });
  navigator.serviceWorker.register('/sw.js').catch(function () {});
}

/* init */
function init() {
  applyStatic();
  setLangCookie();
  renderChips();
  $('month').value = today().slice(0, 7);
  $('edate').value = today();
  $('iDate').value = today();
  checkLoginError();
  fetchGoogleStatus();
  load().then(function () {
    if (justVerified) { justVerified = false; hideVerify(); toast(t('verify.success')) }
  }).catch(function (e) {
    if (e && e.status === 401) {
      $('login').hidden = false;
      if (justVerified) { justVerified = false; showLerr(t('verify.success'), true) }
    }
  });
}
loadLoc().then(init).catch(function () { init() });
