var CATS = [];
var CAT_ICON = { 'طعام': '🍽️', 'مواصلات': '🚌', 'فواتير': '🧾', 'صحة': '💊', 'ترفيه': '🎮', 'ملابس': '👕', 'تعليم': '📚', 'أخرى': '📌' };
var CATEGORY_COLOR_TOKENS = ['--category-1', '--category-2', '--category-3', '--category-4', '--category-5', '--category-6', '--category-7', '--category-8'];
var CATEGORY_COLOR_CACHE = Object.create(null);
var D = { income: 0, baseIncome: 0, savePct: 20, currency: 'جنيه', expenses: [], fixed: [], budgets: [], incomeEntries: [], members: [] };
var RECURRING = [], OFFLINE_FLUSH_BUSY = false;
var GOALS = [];
var HISTORY = [], timer, editId = null, catSel = 'طعام';
var editingCat = null, catMenuFor = null, suppressUntil = 0, lpTimer = null, lpStart = null, lpFired = false;
var catManageMode = false, catFilter = '', dayFilter = '', expSort = 'newest', confirmRes = null, chartActiveIdx = -1, expVisible = 30;
var calSelectedDate = today(), calView = 'month', calLayer = 'all', popYear = new Date().getFullYear(), calMeta = null;
var THEME = (function () {
  try {
    var s = localStorage.getItem('masrofy.theme');
    if (s === 'light' || s === 'dark' || s === 'auto') return s;
  } catch (e) {}
  return 'auto';
})();
var mode = 'login'; // login | register | forgot | reset | 2fa
var resetToken = '', googleOn = false, hadSession = false, justVerified = false;
var twoFactorOn = false, tfaState = 'off', toastTimer;
var gmailAccounts = [];
var ME_INFO = null, FAMILY_INFO = null;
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
function t(k) {
  var s = LOC[k];
  if (s == null) return k;
  var args = Array.prototype.slice.call(arguments, 1);
  if (args.length === 1 && Array.isArray(args[0])) args = args[0];
  for (var i = 0; i < args.length; i++) s = s.split('{' + i + '}').join(String(args[i]));
  return s;
}
function tCat(c) { return has('cat.' + c) ? LOC['cat.' + c] : c }
function curLabel(c) { return has('cur.' + c) ? LOC['cur.' + c] : c }
function fmt(n) { return Math.round(n).toLocaleString(LANG === 'ar' ? 'ar-EG' : 'en-US') }
function money(n) { return fmt(n) + ' ' + curLabel(D.currency) }
function formatDate(iso) {
  var p = String(iso || '').split('-');
  if (p.length !== 3) return iso || '';
  try { return new Intl.DateTimeFormat(calLoc(), { year: 'numeric', month: 'short', day: 'numeric' }).format(new Date(+p[0], +p[1] - 1, +p[2])); }
  catch (e) { return iso; }
}
function today() { var d = new Date(); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0') }
function M() { return $('month').value || today().slice(0, 7) }
function icon(c) { return CAT_ICON[c] || '📌' }
function catColor(c) {
  if (CATEGORY_COLOR_CACHE[c]) return CATEGORY_COLOR_CACHE[c];
  var hash = 0;
  for (var i = 0; i < c.length; i++) hash = (hash * 31 + c.charCodeAt(i)) | 0;
  var token = CATEGORY_COLOR_TOKENS[Math.abs(hash) % CATEGORY_COLOR_TOKENS.length];
  CATEGORY_COLOR_CACHE[c] = getComputedStyle(document.documentElement).getPropertyValue(token).trim() || 'var(--accent)';
  return CATEGORY_COLOR_CACHE[c];
}
function haptic(duration) {
  try {
    if (navigator.userActivation && !navigator.userActivation.isActive) return;
    if (navigator.vibrate) navigator.vibrate(duration || 12);
  } catch (e) {}
}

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
  if ($('catManageBtn')) $('catManageBtn').textContent = t(catManageMode ? 'cats.done' : 'cats.manage');
  if ($('expSortLbl')) $('expSortLbl').textContent = t(expSort === 'amount' ? 'expenses.sortAmount' : 'expenses.sortNewest');
  applyTheme(THEME);
  if ($('balanceBlurBtn')) setBalanceBlur(document.body.classList.contains('balance-blurred'));
  updateLoginTexts();
  renderTfa();
  updateMonthPill();
}

function applyTheme(mode) {
  THEME = mode === 'light' || mode === 'dark' ? mode : 'auto';
  if (THEME === 'auto') delete document.documentElement.dataset.theme;
  else document.documentElement.dataset.theme = THEME;
  try { localStorage.setItem('masrofy.theme', THEME) } catch (e) {}
  var btn = $('themeBtn');
  if (btn) {
    var activeMode = THEME === 'auto' ? (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light') : THEME;
    btn.textContent = activeMode === 'light' ? '☀️' : '🌙';
    var lbl = t('theme.switch') + ' (' + t('theme.' + THEME) + ')';
    btn.title = lbl;
    btn.setAttribute('aria-label', lbl);
  }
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

function toast(msg, actionLabel, onAction) {
  var el = $('toast');
  el.innerHTML = '';
  var sp = document.createElement('span');
  sp.textContent = msg;
  el.appendChild(sp);
  if (actionLabel && onAction) {
    var btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'toast-undo';
    btn.textContent = actionLabel;
    btn.onclick = function () { el.hidden = true; el.classList.remove('show'); clearTimeout(toastTimer); onAction() };
    el.appendChild(btn);
  }
  el.hidden = false;
  requestAnimationFrame(function () { el.classList.add('show') });
  clearTimeout(toastTimer);
  toastTimer = setTimeout(function () { el.classList.remove('show'); el.hidden = true }, actionLabel ? 5000 : 3500);
}
function reportLoadError(error) {
  if (error && error.status === 401) return;
  var detail = error && error.message ? error.message : t('api.error');
  toast(t('data.loadFailed', detail), t('common.retry'), function () {
    load().catch(reportLoadError);
  });
}

function askConfirm(msg, okLabel) {
  return new Promise(function (resolve) {
    confirmRes = resolve;
    $('confirmMsg').textContent = msg;
    $('confirmOk').textContent = okLabel || t('confirm.delete');
    $('confirmBack').hidden = false;
    $('confirmDlg').hidden = false;
    $('confirmCancel').focus();
  });
}
function closeConfirm(val) {
  if (!confirmRes) return;
  var r = confirmRes; confirmRes = null;
  $('confirmBack').hidden = true;
  $('confirmDlg').hidden = true;
  r(!!val);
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
  }).catch(reportLoadError);
}

function setLang(l) {
  LANG = l;
  try { localStorage.setItem('masrofy.lang', l) } catch (e) {}
  setLangCookie();
  loadLoc().then(function () {
    applyStatic();
    renderChips();
    loadReminderSettings();
    if ($('login').hidden) { render(); renderRecurringExpenses(); renderSavingsGoals(); loadCategoryComparison().catch(function () {}); }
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
function post(p, body) { return p === '/expenses' ? postExpense(body) : api(p, { method: 'POST', body: JSON.stringify(body || {}) }) }
async function apiReadThrough(path, resource) {
  var user = cachedUserName(), key = user ? 'masrofy.resource.' + user + '.' + resource : '';
  try {
    var data = await api(path);
    if (key) { try { localStorage.setItem(key, JSON.stringify(data)); } catch (e) {} }
    return data;
  } catch (e) {
    if (!navigator.onLine && key) {
      try { var saved = localStorage.getItem(key); if (saved) return JSON.parse(saved); } catch (cacheError) {}
    }
    throw e;
  }
}
function offlineQueueKey(user) { return 'masrofy.pendingExpenses.' + user; }
function cachedUserName() {
  var name = (ME_INFO && ME_INFO.username) || '';
  if (!name) { try { name = localStorage.getItem('masrofy.cacheUser') || ''; } catch (e) {} }
  return name;
}
function readOfflineExpenses(user) {
  try { return JSON.parse(localStorage.getItem(offlineQueueKey(user)) || '[]'); } catch (e) { return []; }
}
function saveMonthCache() {
  var user = cachedUserName();
  if (!user) return;
  try { localStorage.setItem('masrofy.data.' + user + '.' + M(), JSON.stringify(D)); } catch (e) {}
}
function queueOfflineExpense(body) {
  var user = cachedUserName();
  if (!user) throw new Error(t('offline.noAccount'));
  var queue = readOfflineExpenses(user);
  var item = { clientKey: 'web-' + Date.now().toString(36) + '-' + Math.random().toString(36).slice(2, 10), localId: -(Date.now()), amount: body.amount, cat: body.cat, date: body.date, note: body.note || '' };
  queue.push(item);
  localStorage.setItem(offlineQueueKey(user), JSON.stringify(queue));
  D.expenses.unshift({ id: item.localId, amount: item.amount, cat: item.cat, date: item.date, note: item.note, pending: true });
  saveMonthCache();
  render();
  toast(t('offline.queued'));
  return { offlineQueued: true, id: item.localId };
}
async function flushOfflineExpenses(user) {
  if (OFFLINE_FLUSH_BUSY || !user || !navigator.onLine) return false;
  var queue = readOfflineExpenses(user);
  if (!queue.length) return false;
  OFFLINE_FLUSH_BUSY = true;
  var remaining = queue.slice();
  try {
    for (var i = 0; i < queue.length; i++) {
      var item = queue[i];
      await api('/expenses', { method: 'POST', body: JSON.stringify({ amount: item.amount, cat: item.cat, date: item.date, note: item.note, clientKey: item.clientKey }) });
      remaining = remaining.filter(function (x) { return x.clientKey !== item.clientKey; });
      localStorage.setItem(offlineQueueKey(user), JSON.stringify(remaining));
    }
    return true;
  } finally { OFFLINE_FLUSH_BUSY = false; }
}
window.addEventListener('online', function () {
  var user = cachedUserName();
  flushOfflineExpenses(user).then(function (flushed) { if (flushed && ME_INFO) return load(); }).catch(function (e) { toast(e.message || t('api.error')); });
});
function postExpense(body) {
  if (!navigator.onLine) return Promise.resolve(queueOfflineExpense(body));
  return api('/expenses', { method: 'POST', body: JSON.stringify(body || {}) }).catch(function (e) {
    if (e instanceof TypeError) return queueOfflineExpense(body);
    throw e;
  });
}
function put(p, body) { return api(p, { method: 'PUT', body: JSON.stringify(body || {}) }) }

function setUserName(name) {
  var pill = $('userName'), txt = $('userNameTxt'), ava = $('userAva'), heroU = $('heroUser');
  var huAva = $('huAva'), huName = $('huName'), dUser = $('drawerUser');
  var clean = (name || '').trim();
  if (!clean) { ME_INFO = null; FAMILY_INFO = null; closeUserPop(); closeMobileDrawer(); }
  var ini = clean ? clean.charAt(0).toUpperCase() : '';
  if (txt) txt.textContent = clean;
  else if (pill) pill.textContent = clean;
  if (ava) ava.textContent = ini;
  if (pill) {
    pill.hidden = !clean;
    if (clean) pill.title = clean;
  }
  if (heroU) {
    if (huAva) huAva.textContent = ini;
    if (huName) huName.textContent = clean;
    if (!huAva && !huName) heroU.textContent = clean;
    heroU.hidden = !clean;
  }
  if (dUser) dUser.textContent = clean;
}
function renderUserMenu() {
  var name = (ME_INFO && ME_INFO.username) || '';
  if ($('upAva')) $('upAva').textContent = name ? name.charAt(0).toUpperCase() : '';
  if ($('upName')) $('upName').textContent = name;
  if ($('upSub')) $('upSub').textContent = (ME_INFO && ME_INFO.email) || t('user.account');
  var meta = $('upMeta');
  if (meta) {
    var badges = [];
    if (FAMILY_INFO && FAMILY_INFO.name) badges.push('<span class="up-badge">👨‍👩‍👧 ' + esc(t('user.family', FAMILY_INFO.name)) + '</span>');
    badges.push('<span class="up-badge">🔒 ' + esc(twoFactorOn ? t('settings.sec.on') : t('settings.sec.off')) + '</span>');
    meta.innerHTML = badges.join('');
  }
}
function openUserPop() {
  var pop = $('userPop'), back = $('userPopBack');
  if (!pop || !back) return;
  renderUserMenu();
  pop.hidden = false; back.hidden = false;
  if ($('userName')) $('userName').setAttribute('aria-expanded', 'true');
  var r = ($('userName') || $('topBar')).getBoundingClientRect();
  pop.style.left = '0px'; pop.style.top = '0px';
  var pr = pop.getBoundingClientRect(), pad = 10;
  var left = Math.min(Math.max(r.left + r.width / 2 - pr.width / 2, pad), window.innerWidth - pr.width - pad);
  var top = r.bottom + 8;
  if (top + pr.height > window.innerHeight - pad) top = Math.max(pad, window.innerHeight - pr.height - pad);
  pop.style.left = Math.max(left, pad) + 'px';
  pop.style.top = top + 'px';
}
function closeUserPop() {
  if ($('userPop')) $('userPop').hidden = true;
  if ($('userPopBack')) $('userPopBack').hidden = true;
  if ($('userName')) $('userName').setAttribute('aria-expanded', 'false');
}
function openMobileDrawer() {
  if ($('drawerMonthLbl')) $('drawerMonthLbl').textContent = formatShortMonthDay(calSelectedDate || (M() + '-01'));
  if ($('mobileDrawer')) $('mobileDrawer').hidden = false;
  if ($('mobileDrawerBack')) $('mobileDrawerBack').hidden = false;
  if ($('navMenuBtn')) $('navMenuBtn').setAttribute('aria-expanded', 'true');
  if ($('drawerClose')) $('drawerClose').focus();
}
function closeMobileDrawer() {
  if ($('mobileDrawer')) $('mobileDrawer').hidden = true;
  if ($('mobileDrawerBack')) $('mobileDrawerBack').hidden = true;
  if ($('navMenuBtn')) $('navMenuBtn').setAttribute('aria-expanded', 'false');
}

var ACTIVE_ROUTE = 'home';
function routeFromHash(hash) {
  var key = (hash || '').replace(/^#/, '');
  if (key === 'plan' || key === 'budgetSec' || key === 'pagePlan') return 'plan';
  if (key === 'settings' || key === 'pageSettings') return 'settings';
  if (key === 'calendar' || key === 'calendarSec') return 'calendar';
  if (key === 'expenses') return 'expenses';
  return 'home';
}
function setNavActive(route) {
  document.querySelectorAll('[data-route]').forEach(function (el) {
    var active = el.dataset.route === route;
    el.classList.toggle('on', active);
    if (active) el.setAttribute('aria-current', 'page');
    else el.removeAttribute('aria-current');
  });
}
function navigateToRoute(route, options) {
  options = options || {};
  if (['home', 'calendar', 'expenses', 'plan', 'settings'].indexOf(route) < 0) route = 'home';
  ACTIVE_ROUTE = route;
  var inHome = route === 'home' || route === 'calendar' || route === 'expenses';
  $('pageHome').hidden = !inHome;
  $('pagePlan').hidden = route !== 'plan';
  $('pageSettings').hidden = route !== 'settings';
  setNavActive(route);
  if (options.update !== false && location.hash !== '#' + route) history.pushState({ route: route }, '', '#' + route);
  closeMobileDrawer();
  if (options.scroll === false) return;
  var target = route === 'calendar' ? $('calendarSec') : (route === 'expenses' ? $('expenses') : $('main'));
  if (route === 'plan') target = $('pagePlan');
  if (route === 'settings') target = $('pageSettings');
  if (target) target.scrollIntoView({ block: 'start', behavior: options.behavior || 'smooth' });
}
function syncRouteFromLocation() {
  navigateToRoute(routeFromHash(location.hash), { update: false, scroll: true, behavior: 'auto' });
}
window.addEventListener('popstate', syncRouteFromLocation);
window.addEventListener('hashchange', syncRouteFromLocation);

function showSkeletons() {
  var hero = $('hero');
  if (hero) { hero.classList.add('is-loading'); hero.setAttribute('aria-busy', 'true') }
}
function hideSkeletons() {
  var hero = $('hero');
  if (hero) { hero.classList.remove('is-loading'); hero.setAttribute('aria-busy', 'false') }
}
async function load() {
  showSkeletons();
  var me = await api('/me').catch(function () { return null; });
  var cacheUser = (me && me.username) || '';
  if (cacheUser) { try { localStorage.setItem('masrofy.cacheUser', cacheUser); } catch (e) {} }
  if (!cacheUser) { try { cacheUser = localStorage.getItem('masrofy.cacheUser') || ''; } catch (e) {} }
  if (me) { try { await flushOfflineExpenses(cacheUser); } catch (e) { console.warn('Offline expenses will retry:', e); } }
  var cacheKey = cacheUser ? 'masrofy.data.' + cacheUser + '.' + M() : '';
  var fromCache = false;
  try {
    D = await api('/data?month=' + M());
    if (cacheKey) { try { localStorage.setItem(cacheKey, JSON.stringify(D)); } catch (e) {} }
  } catch (e) {
    if (e.status === 401 || !cacheKey) { hideSkeletons(); throw e; }
    try { var cached = localStorage.getItem(cacheKey); if (!cached) throw e; D = JSON.parse(cached); fromCache = true; }
    catch (cacheError) { hideSkeletons(); throw e; }
  }
  hideSkeletons();
  hadSession = true;
  syncCats();
  if (me) {
    ME_INFO = me;
    loadReminderSettings();
    $('pwSec').hidden = !!me.external;
    setUserName(me.username || '');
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
  }
  $('income').value = D.baseIncome || '';
  $('pct').value = D.savePct;
  if (D.currency) $('currency').value = D.currency;
  render();
  if (fromCache) toast(t('offline.cached'));
  loadHistory().catch(function () {});
  loadFamily().catch(function () {});
  loadGmailAccounts().catch(function () {});
  loadRecurringExpenses().catch(function () {});
  loadSavingsGoals().catch(function () {});
  loadCategoryComparison().catch(function () {});
}

async function loadRecurringExpenses() {
  RECURRING = await apiReadThrough('/recurring-expenses', 'recurring');
  renderRecurringExpenses();
}
function renderRecurringExpenses() {
  var box = $('recurringList');
  if (!box) return;
  box.innerHTML = RECURRING.length ? RECURRING.map(function (r) {
    return '<div class="item"><div class="ico" style="background:' + catColor(r.cat) + '1a;color:' + catColor(r.cat) + '">' + icon(r.cat) + '</div><div class="g"><b>' + esc(r.name) + '</b><small>' + esc(t('recurring.dueDay', r.day)) + '</small></div><span class="amt">' + money(r.amount) + '</span><button type="button" class="btn danger" data-rdel="' + r.id + '" aria-label="' + esc(t('recurring.deleteAria', r.name)) + '">' + ICO_DEL + '</button></div>';
  }).join('') : '<div class="empty">' + esc(t('recurring.empty')) + '</div>';
}
async function loadSavingsGoals() {
  GOALS = await apiReadThrough('/savings-goals', 'goals');
  renderSavingsGoals();
}
function renderSavingsGoals() {
  var box = $('goalsList');
  if (!box) return;
  box.innerHTML = GOALS.length ? GOALS.map(function (g) {
    var pct = Math.min(100, Math.round(g.savedAmount / g.targetAmount * 100));
    var days = Math.max(1, Math.ceil((new Date(g.targetDate + 'T00:00:00') - new Date(today() + 'T00:00:00')) / 86400000));
    var months = Math.max(1, Math.ceil(days / 30.44));
    var monthly = Math.max(0, g.targetAmount - g.savedAmount) / months;
    return '<article class="goal-row"><div class="goal-row-head"><b>' + esc(g.name) + '</b><span>' + esc(money(g.savedAmount)) + ' / ' + esc(money(g.targetAmount)) + '</span></div>' +
      '<div class="goal-progress" role="progressbar" aria-label="' + esc(t('savings.progressAria', g.name)) + '" aria-valuenow="' + pct + '" aria-valuemin="0" aria-valuemax="100"><i style="width:' + pct + '%"></i></div>' +
      '<div class="goal-row-meta"><span>' + esc(t('savings.due', formatDate(g.targetDate))) + '</span><span>' + esc(t('savings.monthly', money(monthly))) + '</span></div>' +
      '<div class="goal-progress-edit"><label>' + esc(t('savings.saved')) + '<input type="number" min="0" step="any" inputmode="decimal" data-goalvalue="' + g.id + '" value="' + esc(g.savedAmount) + '"></label>' +
      '<button type="button" class="btn soft sm" data-gsave="' + g.id + '">' + esc(t('form.save')) + '</button>' +
      '<button type="button" class="btn danger" data-gdel="' + g.id + '" aria-label="' + esc(t('savings.deleteAria', g.name)) + '">' + ICO_DEL + '</button></div></article>';
  }).join('') : '<div class="empty">' + esc(t('savings.empty')) + '</div>';
}
async function loadCategoryComparison() {
  var rows = await apiReadThrough('/comparison?month=' + encodeURIComponent(M()), 'comparison-' + M());
  var box = $('comparisonRows');
  if (!box) return;
  var changed = rows.filter(function (r) { return r.current !== r.previous; });
  box.innerHTML = changed.length ? changed.map(function (r) {
    var sentence = r.previous <= 0 ? t('comparison.new', [tCat(r.cat), money(r.current)]) :
      (r.current > r.previous ? t('comparison.more', [Math.abs(r.changePercent), tCat(r.cat)]) : t('comparison.less', [Math.abs(r.changePercent), tCat(r.cat)]));
    return '<p class="comparison-line ' + (r.current > r.previous ? 'up' : 'down') + '">' + esc(sentence) + '</p>';
  }).join('') : '<p class="hint">' + esc(t('comparison.empty')) + '</p>';
}

async function loadGmailAccounts() {
  try {
    gmailAccounts = await api('/google/accounts');
    renderGmailAccounts();
  } catch (e) {
    // Ignore errors if Gmail not configured
    if (e && e.status !== 401) console.warn('Failed to load Gmail accounts:', e);
  }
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
  $('heroLabel').textContent = free >= 0 ? t('hero.available') : t('hero.deficit', money(-free));
  $('heroMain').firstChild.nodeValue = fmt(Math.abs(free));
  $('hero').style.opacity = free < 0 ? '.97' : '1';
  $('hSpent').textContent = fmt(spent + fTotal);
  $('hSaved').textContent = fmt(projected);
  var fixedPct = D.income > 0 ? Math.min(100, Math.round((fTotal / D.income) * 100)) : 0;
  var spentPct = D.income > 0 ? Math.min(100 - fixedPct, Math.round((spent / D.income) * 100)) : 0;
  if ($('hBarFixed')) $('hBarFixed').style.width = fixedPct + '%';
  $('hBar').style.width = spentPct + '%';
  $('hBarL').textContent = t('hero.pctSpent', usedPct);
  $('hDay').textContent = left > 0 ? (daily < 0 ? t('hero.deficitDays', [left, money(-daily)]) : t('hero.daysLeft', [left, money(daily)])) : t('hero.monthOver');
  $('hSaved').className = projected < target ? 'neg' : '';
  var hSt = $('heroStatus');
  if (hSt) {
    if (!D.income) { hSt.hidden = true; }
    else {
      hSt.hidden = false;
      hSt.className = 'h-status' + (free < 0 ? ' bad' : (overCats.length || usedPct > 85 ? ' warn' : ''));
      hSt.textContent = free < 0 ? t('hero.overBadge') : (overCats.length || usedPct > 85 ? t('hero.caution') : t('hero.onTrack'));
    }
  }

  /* stats */
  var st = [
    [t('stats.income'), money(D.income), ''],
    [t('stats.fixed'), fTotal > 0 ? money(fTotal) + (fPaid ? ' · ' + t('stats.paid', fmt(fPaid)) : '') : '<button type="button" class="stat-cta" data-route="plan">' + esc(t('fixed.add')) + '</button>', ''],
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
  renderSmartAmounts();
  renderBudgets();
  renderFixed();
  renderIncomeEntries();
  renderCalendar({ Y: Y, Mo: Mo, dim: dim, t0: t0, cur: cur, spent: spent, fTotal: fTotal, free: free, left: left, daily: daily });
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
  var donutEl = $('catsDonut');
  if (donutEl) {
    if (keys.length && spent > 0) {
      donutEl.hidden = false;
      var r = 40, C = 2 * Math.PI * r, off = 0;
      var segs = keys.map(function (k) {
        var len = (tot[k] / spent) * C;
        var s = '<circle class="donut-seg' + (catFilter === k ? ' on' : '') + '" data-fcat="' + esc(k) + '" cx="56" cy="56" r="' + r + '" stroke="' + catColor(k) + '" stroke-dasharray="' + len.toFixed(2) + ' ' + Math.max(0, C - len).toFixed(2) + '" stroke-dashoffset="-' + off.toFixed(2) + '"/>';
        off += len;
        return s;
      }).join('');
      var topLeg = keys.slice(0, 4).map(function (k) {
        var p = Math.round(tot[k] / spent * 100);
        return '<button type="button" class="donut-lrow' + (catFilter === k ? ' on' : '') + '" data-fcat="' + esc(k) + '">' +
          '<span><i style="background:' + catColor(k) + '"></i>' + esc(tCat(k)) + '</span>' +
          '<span>' + p + '%</span></button>';
      }).join('');
      donutEl.innerHTML = '<div class="donut-wrap"><div class="donut-box"><svg class="donut-svg" viewBox="0 0 112 112" aria-hidden="true">' + segs + '</svg>' +
        '<div class="donut-center"><small>' + esc(t('cats.total')) + '</small><span class="donut-total">' + esc(fmt(spent)) + '</span></div></div>' +
        '<div class="donut-leg">' + topLeg + '</div></div>';
    } else {
      donutEl.hidden = true;
      donutEl.innerHTML = '';
    }
  }
  $('cats').innerHTML = keys.length ? keys.map(function (k) {
    var p = spent ? tot[k] / spent * 100 : 0;
    var b = (D.budgets || []).filter(function (x) { return x.cat === k })[0];
    var over = b && tot[k] > b.limit;
    return '<div class="cat clickable' + (catFilter === k ? ' on' : '') + '" data-fcat="' + esc(k) + '" role="button" tabindex="0"><div class="c-top">' +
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
      (b.limit > 0 ? '<div class="budget-progress" role="progressbar" aria-valuenow="' + Math.min(100, Math.round(b.spent / b.limit * 100)) + '" aria-valuemin="0" aria-valuemax="100"><i class="' + (over ? 'over' : b.spent / b.limit >= .8 ? 'warn' : '') + '" style="width:' + Math.min(100, b.spent / b.limit * 100) + '%"></i></div><small class="budget-alert">' + esc(over ? t('budgets.over') : (b.spent / b.limit >= .8 ? t('budgets.nearLimit') : '')) + '</small>' : '') +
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
      '<div class="g"><b>' + esc(i.note || t('income.noteDefault')) + '</b><small>' + esc(formatDate(i.date)) + '</small>' + who + '</div>' +
      '<span class="amt pos">+' + money(i.amount) + '</span>' +
      '<div class="acts"><button class="btn danger" data-idel="' + i.id + '" aria-label="' + esc(t('income.deleteAria')) + '">' + esc(t('expenses.deleteAria')) + '</button></div></div>';
  }).join('') : '<div class="empty">' + esc(t('income.empty')) + '</div>';
}

function filteredExpenses() {
  var q = ($('q').value || '').trim().toLowerCase();
  var out = D.expenses.filter(function (e) {
    if (dayFilter && e.date !== dayFilter) return false;
    if (catFilter && e.cat !== catFilter) return false;
    if ($('filterFrom').value && e.date < $('filterFrom').value) return false;
    if ($('filterTo').value && e.date > $('filterTo').value) return false;
    if ($('filterMin').value !== '' && e.amount < Number($('filterMin').value)) return false;
    if ($('filterMax').value !== '' && e.amount > Number($('filterMax').value)) return false;
    if (!q) return true;
    return (e.cat + ' ' + tCat(e.cat) + ' ' + e.note + ' ' + e.date + ' ' + formatDate(e.date) + ' ' + e.amount + ' ' + (e.user || '')).toLowerCase().indexOf(q) >= 0;
  });
  if (expSort === 'amount') {
    out = out.slice().sort(function (a, b) { return b.amount - a.amount || b.id - a.id });
  }
  return out;
}

function dateLabel(d) {
  var t0 = today();
  if (d === t0) return t('expenses.today');
  var dt = new Date(t0 + 'T00:00:00');
  dt.setDate(dt.getDate() - 1);
  var y = dt.getFullYear() + '-' + String(dt.getMonth() + 1).padStart(2, '0') + '-' + String(dt.getDate()).padStart(2, '0');
  if (d === y) return t('expenses.yesterday');
  try {
    return new Intl.DateTimeFormat(LANG === 'ar' ? 'ar-EG' : 'en-US', { weekday: 'short', day: 'numeric', month: 'short' }).format(new Date(d + 'T00:00:00'));
  } catch (e) { return d; }
}

function renderExpFilter() {
  var el = $('expCatFilter');
  if (!el) return;
  if (!D.expenses.length) { dayFilter = ''; el.hidden = true; el.innerHTML = ''; return }
  var seen = {}, cats = [];
  D.expenses.forEach(function (e) { if (!seen[e.cat]) { seen[e.cat] = 1; cats.push(e.cat) } });
  if (catFilter && !seen[catFilter]) catFilter = '';
  if (dayFilter && dayFilter.slice(0, 7) !== M()) dayFilter = '';
  if (cats.length < 2 && !catFilter && !dayFilter) { el.hidden = true; el.innerHTML = ''; return }
  el.hidden = false;
  var html = '';
  if (dayFilter) {
    html += '<button type="button" class="f-chip day-chip" data-dayclear="1">📅 ' + esc(t('cal.dayFilterChip', formatDayMonthCompact(dayFilter))) + ' ✕</button>';
  }
  if (cats.length >= 2 || catFilter) {
    html += '<button type="button" class="f-chip' + (!catFilter ? ' on' : '') + '" data-fcat="">' + esc(t('cats.filterClear')) + '</button>';
    html += cats.map(function (c) {
      return '<button type="button" class="f-chip' + (catFilter === c ? ' on' : '') + '" data-fcat="' + esc(c) + '">' + esc(tCat(c)) + '</button>';
    }).join('');
  }
  el.innerHTML = html;
}

var ICO_EDIT = '<svg class="act-ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z"/></svg>';
var ICO_DEL = '<svg class="act-ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M18 6 6 18"/><path d="m6 6 12 12"/></svg>';

function renderExpenses() {
  if ($('repeatLast')) $('repeatLast').hidden = !D.expenses.length;
  renderExpFilter();
  var list = filteredExpenses();
  $('expCount').textContent = fmt(list.length);
  if ($('expTableHead')) $('expTableHead').hidden = !list.length;
  if (!list.length) {
    $('list').innerHTML = '<div class="empty">' + esc(D.expenses.length ? t('expenses.noResults') : t('expenses.empty')) + '</div>';
    return;
  }
  var dayTotals = {};
  if (expSort === 'newest') {
    list.forEach(function (e) { dayTotals[e.date] = (dayTotals[e.date] || 0) + e.amount });
  }
  var lastDay = '', html = [];
  list.slice(0, expVisible).forEach(function (e) {
    if (expSort === 'newest' && e.date !== lastDay) {
      lastDay = e.date;
      html.push('<div class="date-sep"><span>' + esc(dateLabel(e.date)) + '</span><span>' + money(dayTotals[e.date]) + '</span></div>');
    }
    var who = e.user && D.members && D.members.length > 1 ? ' · ' + esc(e.user) : '';
    html.push('<div class="item">' +
      '<div class="ico" style="background:' + catColor(e.cat) + '1a;color:' + catColor(e.cat) + '">' + icon(e.cat) + '</div>' +
      '<div class="g"><b class="e-cat">' + esc(tCat(e.cat)) + '</b>' +
      '<span class="e-note">' + esc(e.note || '') + '</span>' +
      '<small class="e-date">' + esc(formatDate(e.date)) + who + (e.pending ? ' · <span class="pending-label">' + esc(t('offline.pending')) + '</span>' : '') + '</small></div>' +
      '<span class="amt">' + money(e.amount) + '</span>' +
      '<div class="acts">' +
      '<button class="btn ghost sm" type="button" data-eedit="' + e.id + '" aria-label="' + esc(t('expenses.editAria')) + '">' + ICO_EDIT + '</button>' +
      '<button class="btn danger" type="button" data-edel="' + e.id + '" aria-label="' + esc(t('expenses.deleteAria')) + '">' + ICO_DEL + '</button>' +
      '</div></div>');
  });
  if (list.length > expVisible) html.push('<div class="list-more-wrap"><button type="button" class="btn ghost" id="expLoadMore">' + esc(t('expenses.loadMore', [Math.min(expVisible, list.length), list.length])) + '</button></div>');
  $('list').innerHTML = html.join('');
}

function renderSmartAmounts() {
  var counts = {};
  D.expenses.forEach(function (e) { var k = String(Math.round(e.amount)); counts[k] = (counts[k] || 0) + 1; });
  var frequent = Object.keys(counts).filter(function (k) { return counts[k] > 1; }).sort(function (a, b) { return counts[b] - counts[a] || Number(b) - Number(a); }).slice(0, 4);
  var values = frequent.length >= 2 ? frequent : ['50', '100', '200', '500'];
  var buttons = [].slice.call($('quickAmts').querySelectorAll('[data-qamt]'));
  buttons.forEach(function (b, i) { if (values[i] != null) { b.dataset.qamt = values[i]; b.textContent = '+' + fmt(+values[i]); } });
}

/* ---------- calendar ---------- */
function calLoc() { return LANG === 'ar' ? 'ar-EG' : 'en-US' }
function isoDate(y, m, d) {
  return y + '-' + String(m).padStart(2, '0') + '-' + String(d).padStart(2, '0');
}
function formatMonthYear(ym) {
  var p = ym.split('-');
  try {
    return new Intl.DateTimeFormat(calLoc(), { month: 'long', year: 'numeric' }).format(new Date(+p[0], +p[1] - 1, 1));
  } catch (e) { return ym; }
}
function formatShortMonthDay(iso) {
  var p = iso.split('-');
  try {
    return new Intl.DateTimeFormat(calLoc(), { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date(+p[0], +p[1] - 1, +p[2]));
  } catch (e) { return iso; }
}
function formatDayMonthCompact(iso) {
  var p = iso.split('-');
  try {
    return new Intl.DateTimeFormat(calLoc(), { day: 'numeric', month: 'short' }).format(new Date(+p[0], +p[1] - 1, +p[2]));
  } catch (e) { return iso; }
}
function formatFullDay(iso) {
  var p = iso.split('-');
  try {
    return new Intl.DateTimeFormat(calLoc(), { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }).format(new Date(+p[0], +p[1] - 1, +p[2]));
  } catch (e) { return iso; }
}
function compactNum(n) {
  var v = Math.round(n);
  try {
    return new Intl.NumberFormat(calLoc(), { notation: 'compact', maximumFractionDigits: 1 }).format(v);
  } catch (e) {
    return v >= 1000 ? (v / 1000).toFixed(1).replace(/\.0$/, '') + 'k' : fmt(v);
  }
}
function relDayLabel(iso) {
  var t0 = today();
  if (iso === t0) return t('cal.today');
  var a = new Date(t0 + 'T00:00:00'), b = new Date(iso + 'T00:00:00');
  var diff = Math.round((b - a) / 86400000);
  if (diff === -1) return t('expenses.yesterday');
  if (diff === 1) return t('cal.tomorrow');
  if (diff > 1) return t('cal.inDays', diff);
  return t('cal.daysAgo', -diff);
}
function fixedEffectiveDay(f, dim) {
  if (!f.day || f.day <= 0) return 0;
  return Math.min(f.day, dim);
}
function updateMonthPill() {
  var lbl = $('mpLabel');
  if (!lbl) return;
  var m = M();
  var active = calSelectedDate && calSelectedDate.slice(0, 7) === m ? calSelectedDate : m + '-01';
  lbl.textContent = formatShortMonthDay(active);
}
function setMonth(ym, preferredDay) {
  if (!/^\d{4}-\d{2}$/.test(ym)) return;
  var parts = ym.split('-'), y = +parts[0], mo = +parts[1];
  var dim = new Date(y, mo, 0).getDate();
  var curYm = today().slice(0, 7);
  $('month').value = ym;
  if (preferredDay) {
    calSelectedDate = isoDate(y, mo, Math.min(Math.max(preferredDay, 1), dim));
  } else if (ym === curYm) {
    calSelectedDate = today();
  } else {
    var curDay = calSelectedDate ? +calSelectedDate.slice(8) : 1;
    calSelectedDate = isoDate(y, mo, Math.min(Math.max(curDay || 1, 1), dim));
  }
  if (dayFilter && dayFilter.slice(0, 7) !== ym) dayFilter = '';
  updateMonthPill();
  load().catch(function () {});
}
function shiftMonth(delta) {
  var p = M().split('-'), d = new Date(+p[0], +p[1] - 1 + delta, 1);
  setMonth(d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0'));
}
function selectCalDate(iso) {
  if (!iso || !/^\d{4}-\d{2}-\d{2}$/.test(iso)) return;
  var ym = iso.slice(0, 7);
  if (ym !== M()) {
    setMonth(ym, +iso.slice(8));
    return;
  }
  calSelectedDate = iso;
  updateMonthPill();
  if (calMeta) renderCalendar(calMeta);
}
function openMonthPop(anchor) {
  var pop = $('monthPop'), back = $('monthPopBack');
  if (!pop || !back) return;
  popYear = +M().slice(0, 4);
  renderMonthPop();
  pop.hidden = false; back.hidden = false;
  if ($('mpTrigger')) $('mpTrigger').setAttribute('aria-expanded', 'true');
  var r = (anchor || $('monthPillWrap')).getBoundingClientRect();
  pop.style.left = '0px'; pop.style.top = '0px';
  var pr = pop.getBoundingClientRect(), pad = 10;
  var left = Math.min(Math.max(r.left + r.width / 2 - pr.width / 2, pad), window.innerWidth - pr.width - pad);
  var top = r.bottom + 8;
  if (top + pr.height > window.innerHeight - pad) top = Math.max(pad, window.innerHeight - pr.height - pad);
  pop.style.left = Math.max(left, pad) + 'px';
  pop.style.top = top + 'px';
}
function closeMonthPop() {
  if ($('monthPop')) $('monthPop').hidden = true;
  if ($('monthPopBack')) $('monthPopBack').hidden = true;
  if ($('mpTrigger')) $('mpTrigger').setAttribute('aria-expanded', 'false');
}
function renderMonthPop() {
  if ($('mpYearVal')) $('mpYearVal').textContent = LANG === 'ar' ? popYear.toLocaleString('ar-EG', { useGrouping: false }) : String(popYear);
  var grid = $('mpMonthsGrid');
  if (!grid) return;
  var activeYm = M(), nowYm = today().slice(0, 7), html = [];
  for (var mo = 1; mo <= 12; mo++) {
    var ym = popYear + '-' + String(mo).padStart(2, '0');
    var label;
    try { label = new Intl.DateTimeFormat(calLoc(), { month: 'short' }).format(new Date(popYear, mo - 1, 1)); }
    catch (e) { label = String(mo); }
    html.push('<button type="button" class="mp-mbtn' + (ym === activeYm ? ' on' : '') + (ym === nowYm ? ' now' : '') + '" data-popm="' + ym + '">' + esc(label) + '</button>');
  }
  grid.innerHTML = html.join('');
}

function buildCalMaps(Y, Mo, dim) {
  var m = isoDate(Y, Mo, 1).slice(0, 7);
  var expByDay = {}, spentByDay = {}, incByDay = {}, incSumByDay = {}, fixByDay = {};
  D.expenses.forEach(function (e) {
    if (!e.date || e.date.slice(0, 7) !== m) return;
    var d = +e.date.slice(8);
    if (!expByDay[d]) expByDay[d] = [];
    expByDay[d].push(e);
    spentByDay[d] = (spentByDay[d] || 0) + e.amount;
  });
  (D.incomeEntries || []).forEach(function (i) {
    if (!i.date || i.date.slice(0, 7) !== m) return;
    var d = +i.date.slice(8);
    if (!incByDay[d]) incByDay[d] = [];
    incByDay[d].push(i);
    incSumByDay[d] = (incSumByDay[d] || 0) + i.amount;
  });
  (D.fixed || []).forEach(function (f) {
    var d = fixedEffectiveDay(f, dim);
    if (d > 0) {
      if (!fixByDay[d]) fixByDay[d] = [];
      fixByDay[d].push(f);
    }
  });
  return { expByDay: expByDay, spentByDay: spentByDay, incByDay: incByDay, incSumByDay: incSumByDay, fixByDay: fixByDay };
}

function renderCalendar(meta) {
  if (!$('calendarSec')) return;
  calMeta = meta;
  var Y = meta.Y, Mo = meta.Mo, dim = meta.dim, t0 = meta.t0, cur = meta.cur;
  var m = isoDate(Y, Mo, 1).slice(0, 7);
  if (!calSelectedDate || calSelectedDate.slice(0, 7) !== m) {
    calSelectedDate = (m === cur ? t0 : m + '-01');
  }
  updateMonthPill();
  if ($('calMonthTitle')) $('calMonthTitle').textContent = formatMonthYear(m);
  if ($('calSelectedPill')) $('calSelectedPill').textContent = formatDayMonthCompact(calSelectedDate);

  var maps = buildCalMaps(Y, Mo, dim);
  var activeDays = 0, peakDay = 0, peakVal = 0, summaryTotal = 0;
  for (var d = 1; d <= dim; d++) {
    var s = calLayer === 'expenses' || calLayer === 'all' ? (maps.spentByDay[d] || 0) : 0;
    if (calLayer === 'income') s = maps.incSumByDay[d] || 0;
    if (calLayer === 'fixed') s = (maps.fixByDay[d] || []).reduce(function (a, f) { return a + f.amount; }, 0);
    summaryTotal += s;
    if (s > 0) {
      activeDays++;
      if (s > peakVal) { peakVal = s; peakDay = d; }
    }
  }
  var elapsed = m === cur ? Math.max(+t0.slice(8), 1) : (m < cur ? dim : 1);
  var avgDay = summaryTotal / elapsed;
  var dailyAllow = meta.left > 0 ? meta.daily : 0;
  var targetBudget = Math.max(D.income - (D.income * D.savePct / 100) - meta.fTotal, 0);
  var pace = dailyAllow > 0 ? dailyAllow : (targetBudget > 0 ? targetBudget / dim : 0);

  /* KPI strip */
  var peakIso = peakDay ? isoDate(Y, Mo, peakDay) : '';
  $('calSummary').innerHTML =
    '<div class="cal-kpi"><small>' + esc(t('cal.activeDays')) + '</small><b>' + fmt(activeDays) + ' / ' + fmt(dim) + '</b></div>' +
    '<div class="cal-kpi"><small>' + esc(t('cal.dailyAvg')) + '</small><b>' + money(avgDay) + '</b></div>' +
    (peakDay
      ? '<button type="button" class="cal-kpi clickable" data-calpick="' + peakIso + '"><small>' + esc(t('cal.peakDay')) + '</small><b><span>' + money(peakVal) + '</span><span class="kpi-sub">' + esc(formatDayMonthCompact(peakIso)) + '</span></b></button>'
      : '<div class="cal-kpi"><small>' + esc(t('cal.peakDay')) + '</small><b>' + esc(t('cal.noSpend')) + '</b></div>') +
    '<div class="cal-kpi"><small>' + esc(t('cal.dailyPace')) + '</small><b>' + (meta.left > 0 ? (dailyAllow < 0 ? esc(t('hero.deficitDays', [meta.left, money(-dailyAllow)])) : money(dailyAllow)) : esc(t('hero.monthOver'))) + '</b></div>';

  /* View switch & layer filter state */
  var isMonth = calView === 'month', isWeek = calView === 'week', isAgenda = calView === 'agenda';
  $('calGridView').hidden = !isMonth;
  if ($('calWeekView')) $('calWeekView').hidden = !isWeek;
  $('calAgendaView').hidden = !isAgenda;
  $('calViewMonthBtn').classList.toggle('on', isMonth);
  $('calViewMonthBtn').setAttribute('aria-selected', String(isMonth));
  if ($('calViewWeekBtn')) {
    $('calViewWeekBtn').classList.toggle('on', isWeek);
    $('calViewWeekBtn').setAttribute('aria-selected', String(isWeek));
  }
  $('calViewAgendaBtn').classList.toggle('on', isAgenda);
  $('calViewAgendaBtn').setAttribute('aria-selected', String(isAgenda));
  var lBtns = document.querySelectorAll('[data-callayer]');
  for (var li = 0; li < lBtns.length; li++) lBtns[li].classList.toggle('on', lBtns[li].dataset.callayer === calLayer);

  var showExp = calLayer === 'all' || calLayer === 'expenses';
  var showFix = calLayer === 'all' || calLayer === 'fixed';
  var showInc = calLayer === 'all' || calLayer === 'income';

  /* Weekdays (Sat-Fri for Arabic, Sun-Sat for English) */
  var weekStart = LANG === 'ar' ? 6 : 0;
  var wdHtml = [];
  for (var w = 0; w < 7; w++) {
    var dow = (weekStart + w) % 7;
    // 2026-12-06 is Sunday (dow 0)
    var refDate = new Date(2026, 11, 6 + dow);
    var wLbl;
    try { wLbl = new Intl.DateTimeFormat(calLoc(), { weekday: 'short' }).format(refDate); }
    catch (e) { wLbl = String(dow); }
    wdHtml.push('<span>' + esc(wLbl) + '</span>');
  }
  $('calWeekdays').innerHTML = wdHtml.join('');

  /* Month Grid */
  var firstDow = new Date(Y, Mo - 1, 1).getDay();
  var lead = (firstDow - weekStart + 7) % 7;
  var totalCells = Math.ceil((lead + dim) / 7) * 7;
  var prevMonthLast = new Date(Y, Mo - 1, 0).getDate();
  var prevY = Mo === 1 ? Y - 1 : Y, prevMo = Mo === 1 ? 12 : Mo - 1;
  var nextY = Mo === 12 ? Y + 1 : Y, nextMo = Mo === 12 ? 1 : Mo + 1;
  var cells = [];

  for (var i = 0; i < totalCells; i++) {
    var dayNum, cellIso, isOut = false;
    if (i < lead) {
      isOut = true;
      dayNum = prevMonthLast - lead + i + 1;
      cellIso = isoDate(prevY, prevMo, dayNum);
    } else if (i >= lead + dim) {
      isOut = true;
      dayNum = i - (lead + dim) + 1;
      cellIso = isoDate(nextY, nextMo, dayNum);
    } else {
      dayNum = i - lead + 1;
      cellIso = isoDate(Y, Mo, dayNum);
    }

    if (isOut) {
      cells.push('<button type="button" class="cal-day is-out" data-caldate="' + cellIso + '" role="gridcell" aria-selected="false" aria-label="' + esc(formatFullDay(cellIso)) + '">' +
        '<div class="cd-top"><span class="cd-num">' + fmt(dayNum) + '</span></div>' +
        '<div class="cd-mid"></div><div class="cd-dots"></div></button>');
      continue;
    }

    var dayExp = showExp ? (maps.expByDay[dayNum] || []) : [];
    var daySpent = showExp ? (maps.spentByDay[dayNum] || 0) : 0;
    var dayInc = showInc ? (maps.incSumByDay[dayNum] || 0) : 0;
    var dayFix = showFix ? (maps.fixByDay[dayNum] || []) : [];
    var hasUnpaid = dayFix.some(function (f) { return !f.paid });
    var hasPaid = dayFix.some(function (f) { return f.paid });

    var heat = 0;
    if (daySpent > 0) {
      if (pace > 0) {
        if (daySpent <= pace * 0.6) heat = 1;
        else if (daySpent <= pace * 1.15) heat = 2;
        else if (daySpent <= pace * 1.75) heat = 3;
        else heat = 4;
      } else if (maxDaySpend > 0) {
        var r = daySpent / maxDaySpend;
        heat = r <= 0.25 ? 1 : (r <= 0.55 ? 2 : (r <= 0.85 ? 3 : 4));
      } else {
        heat = 1;
      }
    }

    var seenC = {}, catDots = [];
    for (var j = 0; j < dayExp.length && catDots.length < 3; j++) {
      var c = dayExp[j].cat;
      if (!seenC[c]) { seenC[c] = 1; catDots.push('<i class="cd-dot" style="background:' + catColor(c) + '"></i>'); }
    }
    if (hasUnpaid) catDots.push('<i class="cd-dot due"></i>');
    else if (hasPaid) catDots.push('<i class="cd-dot paid"></i>');
    if (dayInc > 0) catDots.push('<i class="cd-dot inc"></i>');

    var isToday = cellIso === t0;
    var isSel = cellIso === calSelectedDate;
    var ariaParts = [formatFullDay(cellIso)];
    if (daySpent > 0) ariaParts.push(money(daySpent));
    if (dayInc > 0) ariaParts.push('+' + money(dayInc));
    if (dayFix.length) ariaParts.push(dayFix.map(function (f) { return f.name }).join(', '));
    var barRef = maxDaySpend > 0 ? maxDaySpend : (pace > 0 ? pace * 1.5 : 1);
    var barPct = daySpent > 0 ? Math.min(100, Math.max(10, Math.round((daySpent / barRef) * 100))) : 0;

    cells.push('<button type="button" class="cal-day' + (isToday ? ' is-today' : '') + (isSel ? ' is-selected' : '') + '"' +
      (heat ? ' data-heat="' + heat + '"' : '') +
      ' data-caldate="' + cellIso + '" role="gridcell" aria-selected="' + isSel + '" aria-label="' + esc(ariaParts.join(' · ')) + '">' +
      '<div class="cd-top"><span class="cd-num">' + fmt(dayNum) + '</span>' +
      (dayInc > 0 ? '<span class="cd-inc-tag">+' + esc(compactNum(dayInc)) + '</span>' : '') + '</div>' +
      '<div class="cd-mid">' + (daySpent > 0 ? '<span class="cd-amt">' + esc(compactNum(daySpent)) + '</span>' +
        '<div class="cd-bar"><i style="width:' + barPct + '%"></i></div>' : '') + '</div>' +
      '<div class="cd-dots">' + catDots.join('') + '</div></button>');
  }
  $('calGrid').innerHTML = cells.join('');

  /* Week Strip View */
  if ($('calWeekView')) {
    var selDt = new Date(calSelectedDate + 'T00:00:00');
    var selDiff = (selDt.getDay() - weekStart + 7) % 7;
    var wkStartDt = new Date(selDt);
    wkStartDt.setDate(selDt.getDate() - selDiff);
    var wkEndDt = new Date(wkStartDt);
    wkEndDt.setDate(wkStartDt.getDate() + 6);
    var wkStartIso = isoDate(wkStartDt.getFullYear(), wkStartDt.getMonth() + 1, wkStartDt.getDate());
    var wkEndIso = isoDate(wkEndDt.getFullYear(), wkEndDt.getMonth() + 1, wkEndDt.getDate());
    var wkDaysHtml = [];
    for (var wd = 0; wd < 7; wd++) {
      var curD = new Date(wkStartDt);
      curD.setDate(wkStartDt.getDate() + wd);
      var wIso = isoDate(curD.getFullYear(), curD.getMonth() + 1, curD.getDate());
      var wOut = wIso.slice(0, 7) !== m;
      var wNum = curD.getDate();
      var wExp = !wOut && showExp ? (maps.expByDay[wNum] || []) : [];
      var wSpent = !wOut && showExp ? (maps.spentByDay[wNum] || 0) : 0;
      var wInc = !wOut && showInc ? (maps.incSumByDay[wNum] || 0) : 0;
      var wFix = !wOut && showFix ? (maps.fixByDay[wNum] || []) : [];
      var wDots = [], wSeen = {};
      for (var wj = 0; wj < wExp.length && wDots.length < 3; wj++) {
        var wc = wExp[wj].cat;
        if (!wSeen[wc]) { wSeen[wc] = 1; wDots.push('<i class="cd-dot" style="background:' + catColor(wc) + '"></i>'); }
      }
      if (wFix.some(function (f) { return !f.paid })) wDots.push('<i class="cd-dot due"></i>');
      else if (wFix.some(function (f) { return f.paid })) wDots.push('<i class="cd-dot paid"></i>');
      if (wInc > 0) wDots.push('<i class="cd-dot inc"></i>');
      var wName;
      try { wName = new Intl.DateTimeFormat(calLoc(), { weekday: 'short' }).format(curD); }
      catch (e) { wName = ''; }
      wkDaysHtml.push('<button type="button" class="cw-day' + (wOut ? ' is-out' : '') + (wIso === t0 ? ' is-today' : '') + (wIso === calSelectedDate ? ' is-selected' : '') + '" data-caldate="' + wIso + '">' +
        '<span class="cw-wk">' + esc(wName) + '</span>' +
        '<span class="cw-num">' + fmt(wNum) + '</span>' +
        '<span class="cw-amt">' + (wSpent > 0 ? esc(compactNum(wSpent)) : (wInc > 0 ? '+' + esc(compactNum(wInc)) : '—')) + '</span>' +
        '<div class="cd-dots">' + wDots.join('') + '</div></button>');
    }
    $('calWeekView').innerHTML = '<div class="cw-head">' +
      '<button type="button" class="cal-nav-btn" id="calPrevWeek" aria-label="' + esc(t('cal.prevWeek')) + '">‹</button>' +
      '<b>' + esc(formatDayMonthCompact(wkStartIso)) + ' — ' + esc(formatDayMonthCompact(wkEndIso)) + '</b>' +
      '<button type="button" class="cal-nav-btn" id="calNextWeek" aria-label="' + esc(t('cal.nextWeek')) + '">›</button>' +
      '</div><div class="cw-strip">' + wkDaysHtml.join('') + '</div>';
  }

  /* Agenda View */
  var agHtml = [];
  for (var ad = 1; ad <= dim; ad++) {
    var aIso = isoDate(Y, Mo, ad);
    var aExp = showExp ? (maps.expByDay[ad] || []) : [], aInc = showInc ? (maps.incByDay[ad] || []) : [], aFix = showFix ? (maps.fixByDay[ad] || []) : [];
    if (!aExp.length && !aInc.length && !aFix.length && aIso !== t0) continue;
    var aSpent = showExp ? (maps.spentByDay[ad] || 0) : 0, aIncSum = showInc ? (maps.incSumByDay[ad] || 0) : 0;
    var summaryBits = [];
    if (aExp.length) summaryBits.push(t('cal.itemsCount', aExp.length));
    if (aFix.length) summaryBits.push(aFix.map(function (f) { return f.name }).join(' · '));
    if (!summaryBits.length && aInc.length) summaryBits.push(t('cal.dayIncome'));
    if (!summaryBits.length) summaryBits.push(t('cal.noSpend'));

    var wkShort;
    try { wkShort = new Intl.DateTimeFormat(calLoc(), { weekday: 'short' }).format(new Date(Y, Mo - 1, ad)); }
    catch (e) { wkShort = ''; }

    agHtml.push('<button type="button" class="ag-row' + (aIso === calSelectedDate ? ' on' : '') + (aIso === t0 ? ' today' : '') + '" data-caldate="' + aIso + '">' +
      '<div class="ag-date"><b>' + fmt(ad) + '</b><small>' + esc(wkShort) + '</small></div>' +
      '<div class="ag-mid"><b>' + esc(relDayLabel(aIso)) + '</b><small>' + esc(summaryBits.join(' · ')) + '</small></div>' +
      '<div class="ag-amt">' +
      (aSpent > 0 ? '<b>' + money(aSpent) + '</b>' : '') +
      (aIncSum > 0 ? '<small>+' + money(aIncSum) + '</small>' : '') +
      '</div></button>');
  }
  $('calAgendaView').innerHTML = agHtml.length ? agHtml.join('') : '<div class="empty">' + esc(t('cal.agendaEmpty')) + '</div>';

  renderDayPanel(meta, maps, pace);
}

function renderDayPanel(meta, maps, pace) {
  var panel = $('calDayPanel');
  if (!panel) return;
  var iso = calSelectedDate, d = +iso.slice(8);
  var dayExp = maps.expByDay[d] || [];
  var dayInc = maps.incByDay[d] || [];
  var dayFix = maps.fixByDay[d] || [];
  var daySpent = maps.spentByDay[d] || 0;
  var dayIncSum = maps.incSumByDay[d] || 0;
  var dayFixSum = dayFix.reduce(function (a, f) { return a + f.amount }, 0);
  var isFiltered = dayFilter === iso;

  var html = [];
  html.push('<div class="cdp-head">' +
    '<button type="button" class="cdp-nav" id="calPrevDay" aria-label="' + esc(t('cal.prevDay')) + '" title="' + esc(t('cal.prevDay')) + '">‹</button>' +
    '<div class="cdp-date"><b>' + esc(formatFullDay(iso)) + '</b><small>' + esc(relDayLabel(iso)) + '</small></div>' +
    '<button type="button" class="cdp-nav" id="calNextDay" aria-label="' + esc(t('cal.nextDay')) + '" title="' + esc(t('cal.nextDay')) + '">›</button>' +
    '</div>');

  html.push('<div class="cdp-kpis">' +
    '<div class="cdp-kpi"><small>' + esc(t('cal.daySpent')) + '</small><b>' + money(daySpent) + '</b></div>' +
    '<div class="cdp-kpi"><small>' + esc(t('cal.dayIncome')) + '</small><b class="pos">' + (dayIncSum > 0 ? '+' + money(dayIncSum) : money(0)) + '</b></div>' +
    '<div class="cdp-kpi"><small>' + esc(t('cal.dayFixed')) + '</small><b>' + money(dayFixSum) + '</b></div>' +
    '</div>');

  if (pace > 0 && daySpent > 0) {
    var within = daySpent <= pace;
    html.push('<div class="cdp-pace ' + (within ? 'ok' : 'over') + '">' +
      '<span>' + esc(within ? t('cal.withinPace') : t('cal.abovePace')) + '</span>' +
      '<span>' + money(daySpent) + ' / ' + money(pace) + '</span></div>');
  }

  html.push('<div class="cdp-actions">' +
    '<button type="button" class="btn soft sm" id="calAddExpBtn">' + esc(t('cal.addExpenseDay')) + '</button>' +
    '<button type="button" class="btn ghost sm" id="calAddIncBtn">' + esc(t('cal.addIncomeDay')) + '</button>' +
    '<button type="button" class="btn ghost sm' + (isFiltered ? ' is-active' : '') + '" id="calFilterBtn">' + esc(t(isFiltered ? 'cal.filterDayActive' : 'cal.filterDay')) + '</button>' +
    '</div>');

  if (daySpent > 0 && dayExp.length) {
    var dayCatTot = {};
    dayExp.forEach(function (e) { dayCatTot[e.cat] = (dayCatTot[e.cat] || 0) + e.amount });
    var dayCats = Object.keys(dayCatTot).sort(function (a, b) { return dayCatTot[b] - dayCatTot[a] });
    html.push('<div class="cdp-mix"><div class="cdp-mix-head"><span>' + esc(t('cal.dayMix')) + '</span><span>' + esc(tCat(dayCats[0])) + ' ' + Math.round(dayCatTot[dayCats[0]] / daySpent * 100) + '%</span></div>' +
      '<div class="cdp-mix-bar">' + dayCats.map(function (c) {
        return '<i style="width:' + (dayCatTot[c] / daySpent * 100).toFixed(1) + '%;background:' + catColor(c) + '" title="' + esc(tCat(c) + ': ' + money(dayCatTot[c])) + '"></i>';
      }).join('') + '</div></div>');
  }

  if (CATS.length) {
    html.push('<div class="cdp-quick"><div class="cdp-quick-title">' + esc(t('cal.quickAddTitle')) + '</div>' +
      '<button type="button" class="btn" id="calAddExpBtn">' + esc(t('cal.dayEmptyCta')) + ' · ' + esc(formatDayMonthCompact(calSelectedDate)) + '</button></div>');
  }

  if (dayFix.length) {
    html.push('<div class="cdp-group"><div class="cdp-gtitle"><span>' + esc(t('cal.dayFixedList')) + '</span><span>' + dayFix.length + '</span></div><div class="cdp-list">');
    dayFix.forEach(function (f) {
      var note = f.day > meta.dim ? t('cal.dueEndOfMonth', f.day) : (f.user && D.members && D.members.length > 1 ? f.user : '');
      html.push('<div class="cdp-item">' +
        '<div class="ico" style="background:var(--warn-l);color:var(--warn)">📅</div>' +
        '<div class="g"><b>' + esc(f.name) + '</b>' + (note ? '<small>' + esc(note) + '</small>' : '') + '</div>' +
        '<span class="cdp-badge ' + (f.paid ? 'paid' : 'due') + '">' + esc(t(f.paid ? 'cal.paidBadge' : 'cal.unpaidBadge')) + '</span>' +
        '<span class="amt">' + money(f.amount) + '</span>' +
        '<input type="checkbox" data-pay="' + f.id + '"' + (f.paid ? ' checked' : '') + ' aria-label="' + esc(t('fixed.payAria', f.name)) + '" style="width:18px;height:18px;accent-color:var(--ac);flex:none">' +
        '</div>');
    });
    html.push('</div></div>');
  }

  if (dayInc.length) {
    html.push('<div class="cdp-group"><div class="cdp-gtitle"><span>' + esc(t('cal.dayIncomeList')) + '</span><span>' + dayInc.length + '</span></div><div class="cdp-list">');
    dayInc.forEach(function (i) {
      var who = i.user && D.members && D.members.length > 1 ? i.user : '';
      html.push('<div class="cdp-item">' +
        '<div class="ico" style="background:var(--ac-l);color:var(--ac-ink)">💵</div>' +
        '<div class="g"><b>' + esc(i.note || t('income.noteDefault')) + '</b>' + (who ? '<small>' + esc(who) + '</small>' : '') + '</div>' +
        '<span class="amt pos">+' + money(i.amount) + '</span>' +
        '<div class="acts"><button class="btn danger" type="button" data-idel="' + i.id + '" aria-label="' + esc(t('income.deleteAria')) + '">' + ICO_DEL + '</button></div>' +
        '</div>');
    });
    html.push('</div></div>');
  }

  if (dayExp.length) {
    html.push('<div class="cdp-group"><div class="cdp-gtitle"><span>' + esc(t('cal.dayExpenses')) + '</span><span>' + dayExp.length + '</span></div><div class="cdp-list">');
    dayExp.forEach(function (e) {
      var who = e.user && D.members && D.members.length > 1 ? e.user : '';
      var sub = [e.note || '', who].filter(Boolean).join(' · ');
      html.push('<div class="cdp-item">' +
        '<div class="ico" style="background:' + catColor(e.cat) + '1a;color:' + catColor(e.cat) + '">' + icon(e.cat) + '</div>' +
        '<div class="g"><b>' + esc(tCat(e.cat)) + '</b>' + (sub ? '<small>' + esc(sub) + '</small>' : '') + '</div>' +
        '<span class="amt">' + money(e.amount) + '</span>' +
        '<div class="acts">' +
        '<button class="btn ghost sm" type="button" data-eedit="' + e.id + '" aria-label="' + esc(t('expenses.editAria')) + '">' + ICO_EDIT + '</button>' +
        '<button class="btn danger" type="button" data-edel="' + e.id + '" aria-label="' + esc(t('expenses.deleteAria')) + '">' + ICO_DEL + '</button>' +
        '</div></div>');
    });
    html.push('</div></div>');
  }

  if (!dayFix.length && !dayInc.length && !dayExp.length) {
    html.push('<div class="cdp-empty"><p>' + esc(t('cal.dayEmpty')) + '</p>' +
      '<button type="button" class="btn soft sm" id="calEmptyAddBtn">' + esc(t('cal.dayEmptyCta')) + '</button></div>');
  }

  panel.innerHTML = html.join('');
}

function updateChartInfo(idx) {
  var el = $('chartInfo');
  if (!el) return;
  if (!HISTORY.length || idx < 0 || idx >= HISTORY.length) {
    el.textContent = t('chart.tapHint');
    return;
  }
  chartActiveIdx = idx;
  var cols = $('chart').querySelectorAll('.col');
  for (var i = 0; i < cols.length; i++) cols[i].classList.toggle('on', i === idx);
  var h = HISTORY[idx], total = h.spent + h.fixedTotal, net = h.income - total;
  var label = h.month.slice(5) + '/' + h.month.slice(2, 4);
  el.innerHTML = '<div class="chart-info-vals"><b>' + esc(label) + '</b>' +
    '<span>' + esc(t('chart.incomeTitle', money(h.income))) + '</span>' +
    '<span>' + esc(t('chart.spentTitle', money(total))) + '</span>' +
    '<span class="' + (net < 0 ? 'neg' : 'pos') + '">' + esc(t('chart.net', money(net))) + '</span></div>' +
    (h.month !== M() ? '<button type="button" class="chart-jump" data-jumpmonth="' + esc(h.month) + '">' + esc(t('chart.openMonth')) + '</button>' : '');
}

function renderChart() {
  if (!HISTORY.length) { $('chart').innerHTML = ''; updateChartInfo(-1); return }
  var max = 1, nowIdx = -1;
  HISTORY.forEach(function (h) { max = Math.max(max, h.income, h.spent + h.fixedTotal) });
  var nowM = today().slice(0, 7);
  $('chart').innerHTML = HISTORY.map(function (h, idx) {
    var total = h.spent + h.fixedTotal;
    var sp = Math.max(3, Math.round(total / max * 100));
    var inc = Math.max(3, Math.round(h.income / max * 100));
    var over = total > h.income;
    var label = h.month.slice(5) + '/' + h.month.slice(2, 4);
    if (h.month === nowM) nowIdx = idx;
    return '<div class="col' + (h.month === nowM ? ' now' : '') + '" data-cidx="' + idx + '" tabindex="0" role="button" aria-label="' + esc(label + ' ' + t('chart.spentTitle', money(total))) + '"><div class="bars">' +
      '<div class="b inc" style="height:' + inc + '%" title="' + esc(t('chart.incomeTitle', money(h.income))) + '"></div>' +
      '<div class="b sp' + (over ? ' over' : '') + '" style="height:' + sp + '%" title="' + esc(t('chart.spentTitle', money(total))) + '"></div>' +
      '</div><small>' + esc(label) + '</small></div>';
  }).join('');
  updateChartInfo(nowIdx >= 0 ? nowIdx : HISTORY.length - 1);
}

function renderFamily(f) {
  FAMILY_INFO = f || null;
  if (!f) { $('famNone').hidden = false; $('famYes').hidden = true; return }
  $('famNone').hidden = true; $('famYes').hidden = false;
  $('famTitle').textContent = f.name;
  $('famCodeOut').textContent = f.code;
  $('famMembers').innerHTML = f.members.map(function (m) { return '<span class="member">' + esc(m) + '</span>' }).join('');
}

function renderChips() {
  var html = CATS.map(function (c) {
    var chip = '<button type="button" class="chip' + (c === catSel ? ' on' : '') + '" data-chip="' + esc(c) + '" role="option" aria-selected="' + (c === catSel) + '">' +
      '<span class="dot" style="background:' + catColor(c) + '"></span>' + esc(tCat(c)) + '</button>';
    if (!catManageMode) return chip;
    return '<span class="chip-wrap">' + chip +
      '<button type="button" class="chip-x" data-cdel="' + esc(c) + '" aria-label="' + esc(t('cats.remove')) + '">✕</button></span>';
  }).join('');
  html += '<button type="button" class="chip chip-add" id="catAdd" aria-label="' + esc(t('cats.new')) + '" title="' + esc(t('cats.new')) + '">＋</button>';
  $('catChips').innerHTML = html;
  $('ecat').value = catSel;
  if ($('catManageBtn')) {
    $('catManageBtn').classList.toggle('on', catManageMode);
    $('catManageBtn').textContent = t(catManageMode ? 'cats.done' : 'cats.manage');
  }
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
  if (!(await askConfirm(t('cats.deleteAsk', tCat(name))))) return;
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
$('mpPrev').onclick = function () { shiftMonth(-1) };
$('mpNext').onclick = function () { shiftMonth(1) };
$('mpTrigger').onclick = function () {
  if ($('monthPop').hidden) openMonthPop($('monthPillWrap'));
  else closeMonthPop();
};
$('monthPopBack').onclick = closeMonthPop;
$('mpYearPrev').onclick = function () { popYear--; renderMonthPop() };
$('mpYearNext').onclick = function () { popYear++; renderMonthPop() };
$('mpMonthsGrid').addEventListener('click', function (ev) {
  var b = ev.target.closest('[data-popm]');
  if (!b) return;
  closeMonthPop();
  setMonth(b.dataset.popm);
});
$('mpTodayBtn').onclick = function () {
  closeMonthPop();
  setMonth(today().slice(0, 7), +today().slice(8));
};
$('mpJumpCal').onclick = function () {
  closeMonthPop();
  $('calendarSec').scrollIntoView({ block: 'start', behavior: 'smooth' });
};

$('calPrevMonth').onclick = function () { shiftMonth(-1) };
$('calNextMonth').onclick = function () { shiftMonth(1) };
$('calTodayBtn').onclick = function () { setMonth(today().slice(0, 7), +today().slice(8)) };
$('calMonthPickBtn').onclick = function () { openMonthPop($('calMonthPickBtn')) };
$('calViewMonthBtn').onclick = function () { calView = 'month'; if (calMeta) renderCalendar(calMeta) };
if ($('calViewWeekBtn')) $('calViewWeekBtn').onclick = function () { calView = 'week'; if (calMeta) renderCalendar(calMeta) };
$('calViewAgendaBtn').onclick = function () { calView = 'agenda'; if (calMeta) renderCalendar(calMeta) };

$('calendarSec').addEventListener('click', function (ev) {
  var layer = ev.target.closest('[data-callayer]');
  if (layer) { calLayer = layer.dataset.callayer; if (calMeta) renderCalendar(calMeta); return }
  if (ev.target.closest('#calPrevWeek') || ev.target.closest('#calNextWeek')) {
    var wDelta = ev.target.closest('#calNextWeek') ? 7 : -7;
    var wDt = new Date(calSelectedDate + 'T00:00:00');
    wDt.setDate(wDt.getDate() + wDelta);
    selectCalDate(isoDate(wDt.getFullYear(), wDt.getMonth() + 1, wDt.getDate()));
    return;
  }
  var cell = ev.target.closest('[data-caldate]');
  if (cell) { selectCalDate(cell.dataset.caldate); return }
  var pick = ev.target.closest('[data-calpick]');
  if (pick) { selectCalDate(pick.dataset.calpick); return }
  if (ev.target.closest('#calPrevDay') || ev.target.closest('#calNextDay')) {
    var delta = ev.target.closest('#calNextDay') ? 1 : -1;
    var dt = new Date(calSelectedDate + 'T00:00:00');
    dt.setDate(dt.getDate() + delta);
    selectCalDate(isoDate(dt.getFullYear(), dt.getMonth() + 1, dt.getDate()));
    return;
  }
  if (ev.target.closest('#calAddExpBtn') || ev.target.closest('#calEmptyAddBtn')) {
    $('edate').value = calSelectedDate;
    $('add').scrollIntoView({ block: 'start', behavior: 'smooth' });
    setTimeout(function () { $('eamt').focus() }, 350);
    return;
  }
  if (ev.target.closest('#calAddIncBtn')) {
    $('iDate').value = calSelectedDate;
    $('incomeSec').classList.remove('folded');
    var fb = $('incomeSec').querySelector('[data-fold]');
    if (fb) fb.setAttribute('aria-expanded', 'true');
    $('incomeSec').scrollIntoView({ block: 'start', behavior: 'smooth' });
    setTimeout(function () { $('iAmt').focus() }, 350);
    return;
  }
  if (ev.target.closest('#calFilterBtn')) {
    dayFilter = (dayFilter === calSelectedDate) ? '' : calSelectedDate;
    if (calMeta) renderCalendar(calMeta);
    renderExpenses();
    if (dayFilter && window.innerWidth < 900) $('expenses').scrollIntoView({ block: 'start', behavior: 'smooth' });
  }
});

$('calGrid').addEventListener('keydown', function (ev) {
  var cell = ev.target.closest('[data-caldate]');
  if (!cell) return;
  var step = 0;
  var rtl = LANG === 'ar' ? -1 : 1;
  if (ev.key === 'ArrowRight') step = 1 * rtl;
  else if (ev.key === 'ArrowLeft') step = -1 * rtl;
  else if (ev.key === 'ArrowDown') step = 7;
  else if (ev.key === 'ArrowUp') step = -7;
  else if (ev.key === 'Home') { ev.preventDefault(); selectCalDate(M() + '-01'); var h = $('calGrid').querySelector('[data-caldate="' + M() + '-01"]'); if (h) h.focus(); return }
  else if (ev.key === 'End') { ev.preventDefault(); var p = M().split('-'), dim = new Date(+p[0], +p[1], 0).getDate(), endIso = isoDate(+p[0], +p[1], dim); selectCalDate(endIso); var en = $('calGrid').querySelector('[data-caldate="' + endIso + '"]'); if (en) en.focus(); return }
  if (!step) return;
  ev.preventDefault();
  var dt = new Date(cell.dataset.caldate + 'T00:00:00');
  dt.setDate(dt.getDate() + step);
  var nextIso = isoDate(dt.getFullYear(), dt.getMonth() + 1, dt.getDate());
  selectCalDate(nextIso);
  setTimeout(function () {
    var nextEl = $('calGrid').querySelector('[data-caldate="' + nextIso + '"]');
    if (nextEl) nextEl.focus();
  }, 0);
});

(function () {
  var swipeStart = null;
  function attachSwipe(el, onSwipe) {
    if (!el) return;
    el.addEventListener('pointerdown', function (ev) {
      if (ev.pointerType === 'touch') swipeStart = { x: ev.clientX, y: ev.clientY, el: el };
    });
    el.addEventListener('pointerup', function (ev) {
      if (!swipeStart || swipeStart.el !== el || ev.pointerType !== 'touch') { swipeStart = null; return }
      var dx = ev.clientX - swipeStart.x, dy = ev.clientY - swipeStart.y;
      swipeStart = null;
      if (Math.abs(dx) >= 52 && Math.abs(dy) < 40) onSwipe((dx < 0 ? 1 : -1) * (LANG === 'ar' ? -1 : 1));
    });
  }
  attachSwipe($('calGrid'), shiftMonth);
  attachSwipe($('calWeekView'), function (dir) {
    var dt = new Date(calSelectedDate + 'T00:00:00');
    dt.setDate(dt.getDate() + dir * 7);
    selectCalDate(isoDate(dt.getFullYear(), dt.getMonth() + 1, dt.getDate()));
  });
})();
$('income').oninput = function () {
  D.baseIncome = Math.max(+this.value || 0, 0);
  D.income = D.baseIncome + (D.incomeEntries || []).reduce(function (a, i) { return a + i.amount }, 0);
  render(); saveSettings();
};
$('pct').oninput = function () { D.savePct = Math.min(Math.max(Math.round(+this.value) || 0, 0), 100); render(); saveSettings() };
$('currency').onchange = function () { D.currency = this.value; render(); saveSettings() };
function reminderStorageKey() {
  var cacheUser = '';
  try { cacheUser = localStorage.getItem('masrofy.cacheUser') || ''; } catch (e) {}
  return 'masrofy.reminder.' + ((ME_INFO && ME_INFO.username) || cacheUser || 'account');
}
function loadReminderSettings() {
  try {
    $('reminderEnabled').checked = localStorage.getItem(reminderStorageKey() + '.enabled') === '1';
    $('reminderTime').value = localStorage.getItem(reminderStorageKey() + '.time') || '20:00';
    $('reminderStatus').textContent = t($('reminderEnabled').checked ? 'reminder.active' : 'reminder.hint');
  } catch (e) {}
}
function checkDailyReminder() {
  if (!$('reminderEnabled') || !$('reminderEnabled').checked || !ME_INFO || M() !== today().slice(0, 7)) return;
  if (new Date().toTimeString().slice(0, 5) !== $('reminderTime').value) return;
  var sentKey = reminderStorageKey() + '.sent', sent;
  try { sent = localStorage.getItem(sentKey); } catch (e) { sent = null; }
  if (sent === today() || D.expenses.some(function (e) { return e.date === today(); })) return;
  try { localStorage.setItem(sentKey, today()); } catch (e) {}
  var body = t('reminder.body');
  if (typeof Notification !== 'undefined' && Notification.permission === 'granted') {
    if (navigator.serviceWorker && navigator.serviceWorker.ready) {
      navigator.serviceWorker.ready.then(function (reg) {
        if (reg.showNotification) return reg.showNotification(t('reminder.title'), { body: body, icon: '/icon.svg', tag: 'masrofy-daily-' + today() });
        new Notification(t('reminder.title'), { body: body });
      }).catch(function () { toast(body); });
    } else new Notification(t('reminder.title'), { body: body });
  } else toast(body);
}
loadReminderSettings();
$('reminderEnabled').addEventListener('change', async function () {
  if (this.checked && typeof Notification !== 'undefined' && Notification.permission === 'default') {
    try { await Notification.requestPermission(); } catch (e) {}
  }
  if (this.checked && (typeof Notification === 'undefined' || Notification.permission !== 'granted')) {
    this.checked = false; $('reminderStatus').textContent = t('reminder.permission'); return;
  }
  try { localStorage.setItem(reminderStorageKey() + '.enabled', this.checked ? '1' : '0'); } catch (e) {}
  $('reminderStatus').textContent = t(this.checked ? 'reminder.active' : 'reminder.hint');
});
$('reminderTime').addEventListener('change', function () {
  try { localStorage.setItem(reminderStorageKey() + '.time', this.value); } catch (e) {}
});
setInterval(checkDailyReminder, 30000);
$('q').oninput = renderExpenses;
['filterFrom', 'filterTo', 'filterMin', 'filterMax'].forEach(function (id) { $(id).addEventListener('input', renderExpenses); });
$('advancedSearchBtn').onclick = function () {
  var open = $('advancedSearch').hidden;
  $('advancedSearch').hidden = !open;
  this.setAttribute('aria-expanded', String(open));
};
$('advancedSearchClear').onclick = function () {
  ['filterFrom', 'filterTo', 'filterMin', 'filterMax'].forEach(function (id) { $(id).value = ''; });
  $('q').value = ''; catFilter = ''; dayFilter = ''; expVisible = 30;
  if (calMeta) renderCalendar(calMeta);
  renderCats(D.expenses.reduce(function (a, e) { return a + e.amount }, 0)); renderExpenses();
};

$('catChips').addEventListener('click', function (ev) {
  if (Date.now() < suppressUntil) return;
  var del = ev.target.closest('[data-cdel]');
  if (del) { removeCat(del.dataset.cdel); return }
  if (ev.target.closest('#catAdd')) { openCatAdd(); return }
  var t2 = ev.target.closest('[data-chip]');
  if (!t2) return;
  if (catManageMode) { startEditCat(t2.dataset.chip); return }
  catSel = t2.dataset.chip;
  renderChips();
});
$('catChips').addEventListener('keydown', function (ev) {
  if (ev.key !== 'ArrowLeft' && ev.key !== 'ArrowRight' || !CATS.length) return;
  var chip = ev.target.closest('[data-chip]');
  if (!chip) return;
  ev.preventDefault();
  var dir = (ev.key === 'ArrowRight' ? 1 : -1) * (LANG === 'ar' ? -1 : 1);
  var idx = CATS.indexOf(chip.dataset.chip);
  var next = CATS[(idx + dir + CATS.length) % CATS.length];
  catSel = next;
  renderChips();
  var nextEl = $('catChips').querySelector('[data-chip="' + CSS.escape(next) + '"]');
  if (nextEl) nextEl.focus();
});
$('catManageBtn').addEventListener('click', function () {
  catManageMode = !catManageMode;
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
    haptic(12);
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
window.addEventListener('scroll', function () {
  cancelLongPress(); closeCatMenu();
  if ($('topBar')) $('topBar').classList.toggle('is-scrolled', window.scrollY > 12);
}, { passive: true });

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
document.addEventListener('keydown', function (ev) {
  if (ev.key === 'Escape') {
    closeCatMenu(); closeConfirm(false); closeMonthPop(); closeUserPop(); closeMobileDrawer();
    if (!$('quickAddSheet').hidden) closeQuickAdd();
    return;
  }
  var tag = ev.target && ev.target.tagName;
  var typing = tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT';
  if (typing || !$('login').hidden || !$('confirmDlg').hidden) return;
  if (ev.key === '/') { ev.preventDefault(); $('q').focus(); $('q').select() }
  else if (ev.key === 'n' || ev.key === 'N') { ev.preventDefault(); $('eamt').focus() }
  else if (ev.key === 't' || ev.key === 'T') { ev.preventDefault(); setMonth(today().slice(0, 7), +today().slice(8)) }
});
$('confirmOk').onclick = function () { closeConfirm(true) };
$('confirmCancel').onclick = function () { closeConfirm(false) };
$('confirmBack').onclick = function () { closeConfirm(false) };
$('themeBtn').onclick = function () {
  var resolved = THEME === 'auto' ? (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light') : THEME;
  var next = resolved === 'light' ? 'dark' : 'light';
  applyTheme(next);
};
function setBalanceBlur(enabled) {
  document.body.classList.toggle('balance-blurred', !!enabled);
  var btn = $('balanceBlurBtn');
  if (!btn) return;
  btn.setAttribute('aria-pressed', String(!!enabled));
  var label = t(enabled ? 'balance.show' : 'balance.hide');
  btn.setAttribute('aria-label', label); btn.title = label; btn.textContent = enabled ? '🙈' : '👁';
  if ($('drawerBalanceText')) $('drawerBalanceText').textContent = label;
  if ($('drawerBalanceIcon')) $('drawerBalanceIcon').textContent = enabled ? '🙈' : '👁';
  try { localStorage.setItem('masrofy.blurBalances', enabled ? '1' : '0') } catch (e) {}
}
$('balanceBlurBtn').onclick = function () { setBalanceBlur($('balanceBlurBtn').getAttribute('aria-pressed') !== 'true') };
$('quickAmts').addEventListener('click', function (ev) {
  var q = ev.target.closest('[data-qamt]');
  if (q) {
    var cur = Math.max(+$('eamt').value || 0, 0);
    $('eamt').value = cur + (+q.dataset.qamt);
    $('eamt').focus();
    return;
  }
  if (ev.target.closest('#repeatLast') && D.expenses.length) {
    var last = D.expenses[0];
    catSel = last.cat;
    if (CATS.indexOf(last.cat) < 0) CATS.push(last.cat);
    renderChips();
    $('eamt').value = last.amount;
    $('enote').value = last.note || '';
    $('eamt').focus();
  }
});
['eamt', 'enote'].forEach(function (id) {
  $(id).addEventListener('keydown', function (ev) {
    if (ev.key === 'Enter') { ev.preventDefault(); $('eadd').click() }
  });
});
$('expSort').onclick = function () {
  expSort = expSort === 'newest' ? 'amount' : 'newest';
  $('expSortLbl').textContent = t(expSort === 'amount' ? 'expenses.sortAmount' : 'expenses.sortNewest');
  renderExpenses();
};
function toggleCatFilter(c) {
  catFilter = (catFilter === c) ? '' : c;
  renderCats(D.expenses.reduce(function (a, e) { return a + e.amount }, 0));
  renderExpenses();
}
$('expCatFilter').addEventListener('click', function (ev) {
  if (ev.target.closest('[data-dayclear]')) {
    dayFilter = '';
    if (calMeta) renderCalendar(calMeta);
    renderExpenses();
    return;
  }
  var b = ev.target.closest('[data-fcat]');
  if (!b) return;
  catFilter = b.dataset.fcat;
  renderCats(D.expenses.reduce(function (a, e) { return a + e.amount }, 0));
  renderExpenses();
});
if ($('catsDonut')) {
  $('catsDonut').addEventListener('click', function (ev) {
    var seg = ev.target.closest('[data-fcat]');
    if (!seg) return;
    toggleCatFilter(seg.dataset.fcat);
  });
}
if ($('chartInfo')) {
  $('chartInfo').addEventListener('click', function (ev) {
    var jmp = ev.target.closest('[data-jumpmonth]');
    if (jmp) setMonth(jmp.dataset.jumpmonth);
  });
}
$('cats').addEventListener('click', function (ev) {
  var row = ev.target.closest('[data-fcat]');
  if (!row) return;
  toggleCatFilter(row.dataset.fcat);
  if (window.innerWidth < 900) $('expenses').scrollIntoView({ block: 'start', behavior: 'smooth' });
});
$('cats').addEventListener('keydown', function (ev) {
  if (ev.key !== 'Enter' && ev.key !== ' ') return;
  var row = ev.target.closest('[data-fcat]');
  if (!row) return;
  ev.preventDefault();
  toggleCatFilter(row.dataset.fcat);
});
$('chart').addEventListener('click', function (ev) {
  var col = ev.target.closest('[data-cidx]');
  if (col) updateChartInfo(+col.dataset.cidx);
});
$('chart').addEventListener('mouseover', function (ev) {
  var col = ev.target.closest('[data-cidx]');
  if (col) updateChartInfo(+col.dataset.cidx);
});
$('chart').addEventListener('focusin', function (ev) {
  var col = ev.target.closest('[data-cidx]');
  if (col) updateChartInfo(+col.dataset.cidx);
});
$('catAddSave').onclick = saveCat;
$('catAddCancel').onclick = closeCatAdd;
$('catNew').addEventListener('keydown', function (ev) {
  if (ev.key === 'Enter') { ev.preventDefault(); saveCat() }
  else if (ev.key === 'Escape') closeCatAdd();
});

$('eadd').onclick = async function () {
  if (!$('ecat').value) { openCatAdd(); return }
  if ($('eadd').disabled) return;
  var a = Number($('eamt').value), date = $('edate').value, validAmount = a > 0 && a <= 1_000_000_000 && Number.isFinite(a);
  var dateValue = new Date(date + 'T00:00:00');
  var invalidDate = !date || Number.isNaN(dateValue.getTime()) || dateValue.toISOString().slice(0, 10) !== date;
  $('eamtError').hidden = validAmount;
  $('eamtError').textContent = $('eamtError').hidden ? '' : t('err.invalidAmount');
  $('edateError').hidden = !invalidDate;
  $('edateError').textContent = invalidDate ? (LANG === 'ar' ? 'أدخل تاريخاً صحيحاً' : 'Enter a valid date') : '';
  $('eFormError').hidden = true;
  if (!validAmount) { $('eamt').focus(); return }
  if (invalidDate) { $('edate').focus(); return }
  var editing = !!editId;
  var body = { amount: a, cat: $('ecat').value, date: date, note: $('enote').value };
  var addLabel = $('eadd').textContent;
  $('eadd').disabled = true;
  $('eadd').textContent = addLabel + '…';
  try {
    var wasQueued = false;
    if (editId) { await put('/expenses/' + editId, body); cancelEdit() }
    else { var added = await post('/expenses', body); wasQueued = !!(added && added.offlineQueued); }
    var recurringError = '';
    if (!editing && $('repeatMonthly').checked) {
      try {
        if (!navigator.onLine) throw new Error(t('offline.recurringSetup'));
        await post('/recurring-expenses', { name: body.note.trim() || tCat(body.cat), amount: a, cat: body.cat, note: body.note, day: +date.slice(8) });
      } catch (recErr) { recurringError = recErr.message || t('api.error'); }
      $('repeatMonthly').checked = false;
    }
    $('eamt').value = ''; $('enote').value = '';
    await load();
    toast(recurringError ? t('recurring.savedExpenseFailed', recurringError) : (wasQueued ? t('offline.queued') : (editing ? t('form.saveEdit') + ' ✓' : t('form.add') + ' ✓')));
    $('eamt').focus();
  } catch (e) { $('eFormError').textContent = e.message || t('api.error'); $('eFormError').hidden = false }
  finally { $('eadd').disabled = false; $('eadd').textContent = editId ? t('form.saveEdit') : t('form.add') }
};
$('eamt').addEventListener('input', function () { $('eamtError').hidden = true; $('eFormError').hidden = true });
$('edate').addEventListener('change', function () { $('edateError').hidden = true; $('eFormError').hidden = true });
$('ecancel').onclick = function () { cancelEdit(); $('eamt').value = ''; $('enote').value = '' };

$('fadd').onclick = async function () {
  var a = +$('famt').value, n = $('fname').value.trim();
  $('fnameError').hidden = !!n; $('fnameError').textContent = n ? '' : (LANG === 'ar' ? 'أدخل اسم الالتزام' : 'Enter a commitment name');
  $('famtError').hidden = a > 0 && a <= 1_000_000_000 && Number.isFinite(a); $('famtError').textContent = $('famtError').hidden ? '' : t('err.invalidAmount');
  if (!n) { $('fname').focus(); return }
  if (!(a > 0 && a <= 1_000_000_000 && Number.isFinite(a))) { $('famt').focus(); return }
  if ($('fadd').disabled) return;
  var fixedLabel = $('fadd').textContent;
  $('fadd').disabled = true;
  $('fadd').textContent = fixedLabel + '…';
  try {
    await post('/fixed', { name: n, amount: a, day: Math.round(+$('fday').value) || 0 });
    $('fname').value = ''; $('famt').value = ''; $('fday').value = '';
    await load();
    toast(t('fixed.add') + ' ✓');
  } catch (e) { toast(e.message || t('api.error')) }
  finally { $('fadd').disabled = false; $('fadd').textContent = fixedLabel }
};
$('fname').addEventListener('input', function () { $('fnameError').hidden = true });
$('famt').addEventListener('input', function () { $('famtError').hidden = true });

$('iAdd').onclick = async function () {
  var a = Number($('iAmt').value), date = $('iDate').value, parsed = new Date(date + 'T00:00:00');
  var invalidDate = !date || Number.isNaN(parsed.getTime()) || parsed.toISOString().slice(0, 10) !== date;
  $('iAmtError').hidden = a > 0 && a <= 1_000_000_000 && Number.isFinite(a); $('iAmtError').textContent = $('iAmtError').hidden ? '' : t('err.invalidAmount');
  $('iDateError').hidden = !invalidDate; $('iDateError').textContent = invalidDate ? (LANG === 'ar' ? 'أدخل تاريخاً صحيحاً' : 'Enter a valid date') : '';
  if (!(a > 0 && a <= 1_000_000_000 && Number.isFinite(a))) { $('iAmt').focus(); return }
  if (invalidDate) { $('iDate').focus(); return }
  if ($('iAdd').disabled) return;
  var incomeLabel = $('iAdd').textContent;
  $('iAdd').disabled = true;
  $('iAdd').textContent = incomeLabel + '…';
  try {
    await post('/income', { amount: a, date: date, note: $('iNote').value });
    $('iAmt').value = ''; $('iNote').value = '';
    await load();
    toast(t('income.add') + ' ✓');
  } catch (e) { toast(e.message || t('api.error')) }
  finally { $('iAdd').disabled = false; $('iAdd').textContent = incomeLabel }
};
$('iAmt').addEventListener('input', function () { $('iAmtError').hidden = true });
$('iDate').addEventListener('change', function () { $('iDateError').hidden = true });

$('bSave').onclick = async function () {
  if ($('bSave').disabled) return;
  var rows = [].slice.call(document.querySelectorAll('[data-bcat]'));
  var payload = [];
  for (var i = 0; i < rows.length; i++) {
    var v = +rows[i].value;
    if (rows[i].value !== '' && v > 0) payload.push({ cat: rows[i].dataset.bcat, limit: v });
  }
  var saveBudgetsLabel = $('bSave').textContent;
  $('bSave').disabled = true; $('bSave').textContent = saveBudgetsLabel + '…';
  try {
    await put('/budgets', payload);
    $('bMsg').className = 'ok-msg'; $('bMsg').textContent = t('budgets.saved');
    setTimeout(function () { $('bMsg').textContent = '' }, 2500);
    await load();
  } catch (e) { $('bMsg').className = 'err'; $('bMsg').textContent = e.message || t('api.error') }
  finally { $('bSave').disabled = false; $('bSave').textContent = saveBudgetsLabel }
};
$('bClear').onclick = async function () {
  if (!(await askConfirm(t('confirm.clearBudgets')))) return;
  if ($('bClear').disabled) return;
  var clearBudgetsLabel = $('bClear').textContent;
  $('bClear').disabled = true;
  $('bClear').textContent = clearBudgetsLabel + '…';
  try {
    await put('/budgets', []);
    $('bMsg').className = 'ok-msg'; $('bMsg').textContent = t('budgets.cleared');
    await load();
  } catch (e) { $('bMsg').className = 'err'; $('bMsg').textContent = e.message || t('api.error') }
  finally { $('bClear').disabled = false; $('bClear').textContent = clearBudgetsLabel }
};

$('goalDate').min = today();
$('goalAdd').onclick = async function () {
  var name = $('goalName').value.trim(), target = Number($('goalTarget').value), saved = Number($('goalSaved').value || 0), date = $('goalDate').value;
  var parsed = new Date(date + 'T00:00:00');
  var invalidDate = !date || Number.isNaN(parsed.getTime()) || parsed.toISOString().slice(0, 10) !== date || date < today();
  if (!name || !(target > 0 && target <= 1_000_000_000 && Number.isFinite(target)) || !(saved >= 0 && saved <= 1_000_000_000 && Number.isFinite(saved)) || invalidDate) {
    $('goalError').textContent = t('err.invalidGoal'); $('goalError').hidden = false; return;
  }
  var label = this.textContent; this.disabled = true; this.textContent = label + '…'; $('goalError').hidden = true;
  try {
    await post('/savings-goals', { name: name, targetAmount: target, savedAmount: saved, targetDate: date });
    $('goalName').value = ''; $('goalTarget').value = ''; $('goalSaved').value = '0'; $('goalDate').value = '';
    await loadSavingsGoals(); toast(t('savings.added'));
  } catch (e) { $('goalError').textContent = e.message || t('api.error'); $('goalError').hidden = false; }
  finally { this.disabled = false; this.textContent = label; }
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
  if (!(await askConfirm(t('confirm.leaveFamily')))) return;
  if ($('famLeave').disabled) return;
  $('famLeave').disabled = true;
  try { await post('/family/leave'); renderFamily(null); await load(); toast(t('settings.fam.leave') + ' ✓') }
  catch (e) { $('famMsg').textContent = e.message || t('api.error') }
  finally { $('famLeave').disabled = false }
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
$('xPdf').onclick = function () {
  var rows = filteredExpenses();
  var page = window.open('', '_blank');
  if (!page) { toast(t('expenses.pdfPopup')); return; }
  var tableRows = rows.map(function (e) { return '<tr><td>' + esc(formatDate(e.date)) + '</td><td>' + esc(tCat(e.cat)) + '</td><td>' + esc(e.note || '') + '</td><td>' + esc(money(e.amount)) + '</td></tr>'; }).join('');
  page.document.write('<!doctype html><html lang="' + LANG + '" dir="' + (LANG === 'ar' ? 'rtl' : 'ltr') + '"><meta charset="utf-8"><title>' + esc(t('expenses.title')) + '</title><style>body{font:15px Arial,sans-serif;color:#1b2236;margin:32px}h1{font-size:22px}table{border-collapse:collapse;width:100%}th,td{padding:10px;border:1px solid #dce2ed;text-align:start}th{background:#f1f4fa}@media print{body{margin:12mm}}</style><h1>' + esc(t('expenses.title')) + ' · ' + esc(M()) + '</h1><p>' + esc(t('expenses.pdfCount', rows.length)) + '</p><table><thead><tr><th>' + esc(t('expenses.colDate')) + '</th><th>' + esc(t('expenses.colCat')) + '</th><th>' + esc(t('expenses.colNote')) + '</th><th>' + esc(t('expenses.colAmt')) + '</th></tr></thead><tbody>' + tableRows + '</tbody></table><script>window.onload=function(){window.print()}<\/script></html>');
  page.document.close();
};

document.addEventListener('click', async function (ev) {
  if (ev.target.closest('#expLoadMore')) { expVisible += 30; renderExpenses(); return }
  var gsave = ev.target.closest('[data-gsave]');
  if (gsave) {
    var goal = GOALS.filter(function (g) { return g.id === +gsave.dataset.gsave; })[0];
    var input = document.querySelector('[data-goalvalue="' + gsave.dataset.gsave + '"]');
    var savedValue = Number(input && input.value);
    if (!goal || !(savedValue >= 0 && Number.isFinite(savedValue))) { toast(t('err.invalidSavedAmount')); return; }
    gsave.disabled = true;
    try { await put('/savings-goals/' + goal.id, { name: goal.name, targetAmount: goal.targetAmount, savedAmount: savedValue, targetDate: goal.targetDate }); await loadSavingsGoals(); toast(t('savings.updated')); }
    catch (e) { toast(e.message || t('api.error')); }
    finally { gsave.disabled = false; }
    return;
  }
  var gdel = ev.target.closest('[data-gdel]');
  if (gdel) {
    if (!(await askConfirm(t('savings.deleteAsk')))) return;
    gdel.disabled = true;
    try { await api('/savings-goals/' + gdel.dataset.gdel, { method: 'DELETE' }); await loadSavingsGoals(); toast(t('toast.deleted')); }
    catch (e) { toast(e.message || t('api.error')); }
    finally { gdel.disabled = false; }
    return;
  }
  var rdel = ev.target.closest('[data-rdel]');
  if (rdel) {
    if (!(await askConfirm(t('recurring.deleteAsk')))) return;
    rdel.disabled = true;
    try { await api('/recurring-expenses/' + rdel.dataset.rdel, { method: 'DELETE' }); await loadRecurringExpenses(); toast(t('toast.deleted')); }
    catch (e) { toast(e.message || t('api.error')); }
    finally { rdel.disabled = false; }
    return;
  }
  var edel = ev.target.closest('[data-edel]');
  if (edel) {
    var id = +edel.dataset.edel;
    var item = D.expenses.filter(function (x) { return x.id === id })[0];
    if (!(await askConfirm(t('expenses.deleteAsk')))) return;
    if (id < 0 && item && item.pending) {
      var queuedUser = cachedUserName(), pendingQueue = readOfflineExpenses(queuedUser);
      var queuedItem = pendingQueue.filter(function (x) { return x.localId === id; })[0];
      pendingQueue = pendingQueue.filter(function (x) { return x.localId !== id; });
      localStorage.setItem(offlineQueueKey(queuedUser), JSON.stringify(pendingQueue));
      D.expenses = D.expenses.filter(function (x) { return x.id !== id; }); saveMonthCache(); render();
      toast(t('toast.deleted'), t('toast.undo'), function () {
        var q = readOfflineExpenses(queuedUser); q.push(queuedItem); localStorage.setItem(offlineQueueKey(queuedUser), JSON.stringify(q));
        D.expenses.unshift(item); saveMonthCache(); render(); toast(t('toast.undo') + ' ✓');
      });
      return;
    }
    edel.disabled = true;
    try {
      await api('/expenses/' + id, { method: 'DELETE' });
      if (editId === id) cancelEdit();
      await load();
      if (item) {
        toast(t('toast.deleted'), t('toast.undo'), async function () {
          try {
          await post('/expenses', { amount: item.amount, cat: item.cat, date: item.date, note: item.note || '' });
          await load();
          toast(t('toast.undo') + ' ✓');
          } catch (e) { toast(e.message || t('api.error')) }
        });
      }
    } catch (e) { toast(e.message || t('api.error')) }
    finally { edel.disabled = false }
    return;
  }
  var fdel = ev.target.closest('[data-fdel]');
  if (fdel) {
    if (!(await askConfirm(t('fixed.deleteAsk')))) return;
    fdel.disabled = true;
    try { await api('/fixed/' + fdel.dataset.fdel, { method: 'DELETE' }); await load(); toast(t('toast.deleted')) }
    catch (e) { toast(e.message || t('api.error')) }
    finally { fdel.disabled = false }
    return;
  }
  var idel = ev.target.closest('[data-idel]');
  if (idel) {
    if (!(await askConfirm(t('income.deleteAsk')))) return;
    idel.disabled = true;
    try { await api('/income/' + idel.dataset.idel, { method: 'DELETE' }); await load(); toast(t('toast.deleted')) }
    catch (e) { toast(e.message || t('api.error')) }
    finally { idel.disabled = false }
    return;
  }
  var eedit = ev.target.closest('[data-eedit]');
  if (eedit) {
    var eid = +eedit.dataset.eedit;
    var e = D.expenses.filter(function (x) { return x.id === eid })[0];
    if (!e) return;
    editId = eid;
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
  var greconnect = ev.target.closest('[data-greconnect]');
  if (greconnect) {
    var email = greconnect.dataset.greconnect;
    location.href = '/api/google/connect';
    return;
  }
  var gdisconnect = ev.target.closest('[data-gdisconnect]');
  if (gdisconnect) {
    var email = gdisconnect.dataset.gdisconnect;
    if (!(await askConfirm(t('settings.gmail.disconnect') + ' ' + email + '?', t('confirm.yes')))) return;
    try {
      await post('/google/disconnect', { email: email });
      gmailMsg(t('settings.gmail.disconnect') + ' ✓', true);
      await loadGmailAccounts();
    } catch (e) {
      gmailMsg(e.message);
    }
    return;
  }
});
document.addEventListener('change', async function (ev) {
  var el = ev.target;
  if (el.dataset && el.dataset.pay) {
    var desired = el.checked; el.disabled = true;
    try { await post('/fixed/' + el.dataset.pay + '/pay?month=' + M() + '&paid=' + desired); await load(); toast(t('fixed.updated')) }
    catch (e) { el.checked = !desired; toast(e.message || t('api.error')) }
    finally { el.disabled = false }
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
  setUserName('');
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
$('gmailLink').onclick = async function () {
  if (!googleOn) { gmailMsg(t('err.googleNotConfigured')); return }
  try {
    gmailMsg(t('settings.gmail.connecting'));
    location.href = '/api/google/connect';
  } catch (e) {
    gmailMsg(e.message);
  }
};
function checkLoginError() {
  var p = new URLSearchParams(location.search);
  var err = p.get('loginError');
  var reset = p.get('resetToken');
  var ev = p.get('emailVerified');
  var ve = p.get('verifyError');
  var gl = p.get('gmailLinked');
  var ge = p.get('gmailError');
  if (ev) justVerified = true;
  if (gl) {
    gmailMsg(t('settings.gmail.linked'), true);
    if ($('login').hidden) {
      navigateToRoute('settings');
      $('secSec').open = true;
      $('secSec').scrollIntoView({ block: 'start', behavior: 'smooth' });
    }
  }
  if (ge) {
    var key = ge;
    gmailMsg(has(key) ? t(key) : ge);
    if ($('login').hidden) {
      navigateToRoute('settings');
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
  if (err || reset || ve || ev || gl || ge) history.replaceState(null, '', location.pathname);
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

function renderGmailAccounts() {
  var container = $('gmailAccounts');
  if (!container) return;
  if (!gmailAccounts.length) {
    container.innerHTML = '<p class="empty">' + esc(t('settings.gmail.noAccounts')) + '</p>';
    return;
  }
  container.innerHTML = gmailAccounts.map(function (a) {
    var statusHtml = a.needsReconnect
      ? '<span class="status-badge warn">' + esc(t('settings.gmail.needsReconnect')) + '</span>'
      : '<span class="status-badge ok">' + esc(t('settings.gmail.connected', a.googleEmail)) + '</span>';
    var reconnectBtn = a.needsReconnect
      ? '<button type="button" class="btn soft sm" data-greconnect="' + esc(a.googleEmail) + '">' + esc(t('settings.gmail.reconnect')) + '</button>'
      : '';
    return '<div class="gmail-account">' +
      '<div class="gmail-account-info">' +
      '<span class="gmail-email">' + esc(a.googleEmail) + '</span>' +
      '<span class="gmail-date">' + esc(formatShortMonthDay(a.connectedAt.split('T')[0])) + '</span>' +
      '</div>' +
      '<div class="gmail-account-actions">' +
      statusHtml +
      reconnectBtn +
      '<button type="button" class="btn ghost sm danger" data-gdisconnect="' + esc(a.googleEmail) + '">' + esc(t('settings.gmail.disconnect')) + '</button>' +
      '</div>' +
      '</div>';
  }).join('');
}

function gmailMsg(msg, ok) {
  var el = $('gmailMsg');
  if (el) {
    el.className = ok ? 'ok-msg' : 'err';
    el.textContent = msg || '';
  }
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
  if (!(await askConfirm(t('settings.logoutAllHint'), t('confirm.yes')))) return;
  try {
    await post('/logout-all');
    hadSession = false;
    setUserName('');
    hideVerify();
    mode = 'login';
    $('login').hidden = false;
    showLerr(t('session.expired'), true);
    updateLoginTexts();
    window.scrollTo(0, 0);
  } catch (e) {}
};

/* language toggle & account/drawer triggers */
[].slice.call(document.querySelectorAll('.langToggle')).forEach(function (b) {
  b.addEventListener('click', function () { setLang(LANG === 'ar' ? 'en' : 'ar') });
});
if ($('userName')) {
  $('userName').addEventListener('click', function () {
    if ($('userPop') && $('userPop').hidden) openUserPop();
    else closeUserPop();
  });
}
if ($('userPopBack')) $('userPopBack').addEventListener('click', closeUserPop);
if ($('userPop')) {
  $('userPop').addEventListener('click', function (ev) {
    var b = ev.target.closest('[data-upact]');
    if (!b) return;
    var act = b.dataset.upact;
    closeUserPop();
    if (act === 'security') {
      navigateToRoute('settings');
      if ($('secSec')) { $('secSec').open = true; $('secSec').scrollIntoView({ block: 'start', behavior: 'smooth' }); }
    } else if (act === 'family') {
      navigateToRoute('settings');
      if ($('famSec')) { $('famSec').open = true; $('famSec').scrollIntoView({ block: 'start', behavior: 'smooth' }); }
    } else if (act === 'export') {
      if ($('xCsv')) $('xCsv').click();
    } else if (act === 'logout') {
      if ($('logout')) $('logout').click();
    }
  });
}
if ($('navMenuBtn')) {
  $('navMenuBtn').addEventListener('click', function () {
    if ($('mobileDrawer') && $('mobileDrawer').hidden) openMobileDrawer();
    else closeMobileDrawer();
  });
}
if ($('drawerClose')) $('drawerClose').addEventListener('click', closeMobileDrawer);
if ($('mobileDrawerBack')) $('mobileDrawerBack').addEventListener('click', closeMobileDrawer);
if ($('mobileDrawer')) {
  $('mobileDrawer').addEventListener('click', function (ev) {
    var link = ev.target.closest('[data-drawer-nav]');
    if (link) return;
    if (ev.target.closest('#drawerMonthBtn')) { closeMobileDrawer(); openMonthPop($('topBar')); return }
    if (ev.target.closest('#drawerThemeBtn')) { if ($('themeBtn')) $('themeBtn').click(); return }
    if (ev.target.closest('#drawerLangBtn')) { setLang(LANG === 'ar' ? 'en' : 'ar'); return }
    if (ev.target.closest('#drawerBalanceBtn')) { if ($('balanceBlurBtn')) $('balanceBlurBtn').click(); return }
    if (ev.target.closest('#drawerLogoutBtn')) { closeMobileDrawer(); if ($('logout')) $('logout').click(); return }
  });
}
document.addEventListener('click', function (ev) {
  var link = ev.target.closest('[data-route]');
  if (!link) return;
  ev.preventDefault();
  navigateToRoute(link.dataset.route);
});

/* Quick-add sheet + nav + collapsible mobile cards */
var sheetAmount = '', sheetDate = today(), sheetSaving = false, sheetReturnFocus = null;
function renderSheetAmount() {
  $('sheetAmountValue').textContent = sheetAmount || '0';
  $('sheetAmountCurrency').textContent = curLabel(D.currency);
}
function renderSheetCats() {
  var box = $('sheetCatChips');
  box.innerHTML = CATS.map(function (c) {
    return '<button type="button" class="chip' + (c === catSel ? ' on' : '') + '" role="option" aria-selected="' + (c === catSel) + '" data-sheetcat="' + esc(c) + '">' +
      '<span aria-hidden="true">' + esc(icon(c)) + '</span> ' + esc(tCat(c)) + '</button>';
  }).join('');
}
function openQuickAdd(selectedDate) {
  sheetReturnFocus = document.activeElement;
  sheetAmount = '';
  sheetDate = selectedDate || today();
  $('sheetNote').value = '';
  $('sheetDate').value = sheetDate;
  $('sheetDate').hidden = sheetDate === today();
  $('sheetError').hidden = true;
  $('sheetError').textContent = '';
  renderSheetCats(); renderSheetAmount();
  [].slice.call(document.querySelectorAll('[data-date]')).forEach(function (b) { b.classList.toggle('on', b.dataset.date === (sheetDate === today() ? 'today' : 'custom')) });
  $('sheetBack').hidden = false; $('quickAddSheet').hidden = false;
  requestAnimationFrame(function () { $('sheetBack').classList.add('visible'); $('quickAddSheet').classList.add('visible') });
  $('sheetSave').disabled = false;
  $('sheetNumpad').focus();
}
function closeQuickAdd() {
  $('sheetBack').classList.remove('visible'); $('quickAddSheet').classList.remove('visible');
  setTimeout(function () { $('sheetBack').hidden = true; $('quickAddSheet').hidden = true }, 260);
  if (sheetReturnFocus && sheetReturnFocus.focus) sheetReturnFocus.focus();
}
function editSheetAmount(key) {
  if (key === 'backspace') sheetAmount = sheetAmount.slice(0, -1);
  else if (key === '.') { if (!sheetAmount.includes('.')) sheetAmount = sheetAmount ? sheetAmount + '.' : '0.' }
  else if (/^\d+$/.test(key) && sheetAmount.replace('.', '').length < 12) sheetAmount += key;
  renderSheetAmount(); $('sheetError').hidden = true;
}
$('fab').onclick = openQuickAdd;
$('sheetClose').onclick = closeQuickAdd;
$('sheetCancel').onclick = closeQuickAdd;
$('sheetBack').onclick = closeQuickAdd;
$('sheetNumpad').addEventListener('click', function (ev) {
  var key = ev.target.closest('[data-key]'); if (key) editSheetAmount(key.dataset.key);
});
$('sheetCatChips').addEventListener('click', function (ev) {
  var b = ev.target.closest('[data-sheetcat]'); if (!b) return;
  catSel = b.dataset.sheetcat; renderSheetCats();
});
$('sheetDateChips').addEventListener('click', function (ev) {
  var b = ev.target.closest('[data-date]'); if (!b) return;
  [].slice.call($('sheetDateChips').querySelectorAll('[data-date]')).forEach(function (x) { x.classList.toggle('on', x === b) });
  if (b.dataset.date === 'custom') { $('sheetDate').hidden = false; $('sheetDate').focus() }
  else {
    var d = new Date(); if (b.dataset.date === 'yesterday') d.setDate(d.getDate() - 1);
    sheetDate = isoDate(d.getFullYear(), d.getMonth() + 1, d.getDate()); $('sheetDate').value = sheetDate; $('sheetDate').hidden = true;
  }
});
$('sheetDate').addEventListener('change', function () { sheetDate = this.value; $('sheetError').hidden = true });
$('sheetSave').onclick = async function () {
  if (sheetSaving) return;
  var amount = Number(sheetAmount), date = $('sheetDate').value || sheetDate;
  var parsedDate = new Date(date + 'T00:00:00');
  var invalidDate = !/^\d{4}-\d{2}-\d{2}$/.test(date) || Number.isNaN(parsedDate.getTime()) || parsedDate.toISOString().slice(0, 10) !== date;
  var err = !CATS.length ? t('api.error') : (!(amount > 0 && amount <= 1_000_000_000 && Number.isFinite(amount)) ? t('err.invalidAmount') : (invalidDate ? (LANG === 'ar' ? 'أدخل تاريخاً صحيحاً' : 'Enter a valid date') : ''));
  if (err) { $('sheetError').textContent = err; $('sheetError').hidden = false; return }
  sheetSaving = true; $('sheetSave').disabled = true; $('sheetSave').textContent = t('sheet.addExpense') + '…';
  try {
    var sheetResult = await post('/expenses', { amount: amount, cat: catSel || CATS[0], date: date, note: $('sheetNote').value.trim() });
    await load(); closeQuickAdd(); toast(sheetResult && sheetResult.offlineQueued ? t('offline.queued') : t('form.add') + ' ✓');
  } catch (e) {
    $('sheetError').textContent = e.message || t('api.error'); $('sheetError').hidden = false;
  } finally {
    sheetSaving = false; $('sheetSave').disabled = false; $('sheetSave').textContent = t('sheet.addExpense');
  }
};
[].slice.call(document.querySelectorAll('[data-fold]')).forEach(function (b) {
  var sec = $(b.dataset.fold);
  if (!sec) return;
  if (b.dataset.fold !== 'budgetSec') {
    sec.classList.add('folded');
    b.setAttribute('aria-expanded', 'false');
  }
  function toggleFold() {
    var folded = sec.classList.toggle('folded');
    b.setAttribute('aria-expanded', String(!folded));
  }
  var hdr = sec.querySelector('h2');
  if (hdr) {
    hdr.addEventListener('click', function (ev) {
      if (ev.target.closest('[data-fold]')) return;
      toggleFold();
    });
  }
  b.addEventListener('click', toggleFold);
});
if ('IntersectionObserver' in window) {
  new IntersectionObserver(function (entries) {
    entries.forEach(function (ent) {
      $('fab').classList.toggle('fab-hidden', ent.isIntersecting);
    });
  }, { threshold: 0.15 }).observe($('add'));

  var navSecs = ['#main', '#calendarSec', '#budgetSec', '#expenses', '#settings'];
  new IntersectionObserver(function (entries) {
    entries.forEach(function (ent) {
      if (ent.isIntersecting && ACTIVE_ROUTE !== 'plan' && ACTIVE_ROUTE !== 'settings') setNavActive('home');
    });
  }, { rootMargin: '-35% 0px -55% 0px', threshold: 0 }).observe($('hero'));
  navSecs.slice(1).forEach(function (sel) {
    var el = document.querySelector(sel);
    if (el) new IntersectionObserver(function (entries) {
      entries.forEach(function (ent) {
        if (ent.isIntersecting) setNavActive(routeFromHash(sel));
      });
    }, { rootMargin: '-35% 0px -55% 0px', threshold: 0 }).observe(el);
  });
}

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
  try { setBalanceBlur(localStorage.getItem('masrofy.blurBalances') === '1') } catch (e) { setBalanceBlur(false) }
  setLangCookie();
  renderChips();
  $('month').value = today().slice(0, 7);
  calSelectedDate = today();
  updateMonthPill();
  $('edate').value = today();
  $('iDate').value = today();
  checkLoginError();
  navigateToRoute(routeFromHash(location.hash), { update: false, scroll: false });
  fetchGoogleStatus();
  load().then(function () {
    if (justVerified) { justVerified = false; hideVerify(); toast(t('verify.success')) }
  }).catch(function (e) {
    if (e && e.status === 401) {
      $('login').hidden = false;
      if (justVerified) { justVerified = false; showLerr(t('verify.success'), true) }
    } else reportLoadError(e);
  });
}
if (THEME !== 'auto') document.documentElement.dataset.theme = THEME;
loadLoc().then(init).catch(function () { init() });
