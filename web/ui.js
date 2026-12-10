// Shared localization, session, API, and navigation helpers for the web app.
const iconPaths = {
  home: '<path d="m3 10 9-7 9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1Z"/>',
  search: '<circle cx="10.5" cy="10.5" r="6.8"/><path d="m16 16 5 5"/>',
  edit: '<path d="m4 16 11-11 4 4L8 20l-5 1Zm9-9 4 4m-1-7 1-1a1.5 1.5 0 0 1 2 0l2 2a1.5 1.5 0 0 1 0 2l-1 1"/>',
  bell: '<path d="M18 8a6 6 0 0 0-12 0c0 6-1 7-3 9h18c-2-2-3-3-3-9ZM10 20a2 2 0 0 0 4 0"/>',
  reports: '<path d="M6 3h9l4 4v14H6zM14 3v5h5M9 12h7M9 16h5"/>',
  heart: '<path d="M20.8 4.7a5.2 5.2 0 0 0-7.4 0L12 6.1l-1.4-1.4a5.2 5.2 0 1 0-7.4 7.4L12 21l8.8-8.9a5.2 5.2 0 0 0 0-7.4Z"/>',
  saved: '<path d="M6 3h12v18l-6-4-6 4z"/>',
  user: '<circle cx="12" cy="8" r="4"/><path d="M4 21a8 8 0 0 1 16 0"/>',
  users: '<circle cx="9" cy="8" r="3.5"/><path d="M2 20a7 7 0 0 1 14 0m0-15a3.5 3.5 0 0 1 0 7m2 3a5 5 0 0 1 4 5"/>',
  settings: '<path d="m9.5 3-.6 2.4-2 .9-2.3-.7-2 3.4 1.7 1.8v2.4L2.6 15l2 3.4 2.3-.7 2 .9.6 2.4h5l.6-2.4 2-.9 2.3.7 2-3.4-1.7-1.8v-2.4L21.4 9l-2-3.4-2.3.7-2-.9L14.5 3z"/><circle cx="12" cy="12" r="3"/>',
  message: '<path d="M21 5v13H8l-5 4V5zM7 9h10M7 13h7"/>',
  logout: '<path d="M10 4H4v16h6m4-13 5 5-5 5m-6-5h11"/>',
  shield: '<path d="m12 2 9 4v6c0 4-5 8-9 10-4-2-9-6-9-10V6z"/><path d="m8 12 3 3 5-6"/>',
  map: '<path d="M19 10c0 5-7 12-7 12S5 15 5 10a7 7 0 1 1 14 0Z"/><circle cx="12" cy="10" r="2.3"/>',
  calendar: '<rect x="3" y="5" width="18" height="16" rx="2"/><path d="M7 3v5m10-5v5M3 10h18"/>',
  bag: '<rect x="3" y="7" width="18" height="14" rx="2"/><path d="M8 8V6a4 4 0 0 1 8 0v2M3 13c5 3 13 3 18 0"/>',
  image: '<rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="9" cy="9" r="1.5"/><path d="m3 17 5-5 4 4 4-6 5 6"/>',
  upload: '<path d="M6 18a4.5 4.5 0 0 1-.8-8.9A7 7 0 0 1 18.7 8a5.1 5.1 0 0 1 .3 10M12 21V11m-4 4 4-4 4 4"/>',
  filter: '<path d="M3 7h8m4 0h6M3 17h3m4 0h11"/><circle cx="13" cy="7" r="2"/><circle cx="8" cy="17" r="2"/>',
  arrow: '<path d="M4 12h16m-7-7 7 7-7 7"/>',
  back: '<path d="M20 12H4m7-7-7 7 7 7"/>',
  check: '<path d="m4 12 5 5L20 6"/>',
  chart: '<path d="M3 3v18h18M7 16v-4m5 4V6m5 10v-7"/>',
  box: '<path d="m12 2 9 5v10l-9 5-9-5V7zM3 7l9 5 9-5m-9 5v10"/>',
  clock: '<circle cx="12" cy="12" r="9"/><path d="M12 6v6l4 2"/>',
  match: '<path d="M8 15 6 17a3.5 3.5 0 0 1-5-5l4-4a3.5 3.5 0 0 1 5 0m4 1 2-2a3.5 3.5 0 0 1 5 5l-4 4a3.5 3.5 0 0 1-5 0m-5-3 7-7"/>',
  menu: '<path d="M3 6h18M3 12h18M3 18h18"/>',
  close: '<path d="m5 5 14 14M19 5 5 19"/>'
};
function icon(name) {
  return '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + (iconPaths[name] || '') + '</svg>';
}

const $ = (selector, root = document) => root.querySelector(selector);
function stored(key, fallback) {
  try { return JSON.parse(localStorage.getItem(key) || 'null') ?? fallback; }
  catch { return fallback; }
}
let session = stored('foundit-session', null);
if (!session?.token || !session.user) session = null;
let lang = session?.user.language || localStorage.getItem('foundit-language') || 'ar';
function setLanguage(code) {
  lang = code === 'en' ? 'en' : 'ar';
  document.documentElement.lang = lang;
  document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
  localStorage.setItem('foundit-language', lang);
}
setLanguage(lang);
const t = (ar, en) => lang === 'ar' ? ar : en;
const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, c => ({'&':'&amp;', '<':'&lt;', '>':'&gt;', '"':'&quot;', "'":'&#39;'})[c]);
const e = escapeHtml;
const number = (n, digits = 0) => Number(n).toLocaleString(lang, {maximumFractionDigits: digits});
const date = value => value ? new Date(String(value).length === 10 ? value + 'T12:00:00' : value).toLocaleDateString(lang, {day:'numeric',month:'long',year:'numeric'}) : '—';
const names = {
  home:['الرئيسية','Home'],browse:['تصفّح البلاغات','Browse reports'], guide:['دليل المستخدم','User guide'],
  dashboard:['لوحة المتابعة','Dashboard'], reports:['بلاغاتي','My reports'], matches:['المطابقات','Matches'],
  saved:['المحفوظات','Saved items'],messages:['الرسائل','Messages'],notifications:['الإشعارات','Notifications'],
  profile:['الملف الشخصي','Profile'],settings:['الإعدادات','Settings'], admin:['لوحة الإدارة','Admin dashboard'],
  adminItems:['إدارة الأغراض','Manage items'],adminReports:['جميع البلاغات','All reports'],users:['المستخدمون','Users'],
  analytics:['الإحصاءات','Analytics'],lost:['مفقود','Lost'],found:['معثور عليه','Found'],active:['نشط','Active'],
  matched:['قيد التواصل','Matched'],returned:['تم التسليم','Returned'],closed:['مغلق','Closed'],suggested:['اقتراح للمراجعة','Suggested'],
  contacted:['قيد التواصل','In contact'],confirmed:['تم تأكيد التسليم','Return confirmed'],rejected:['مرفوض','Declined'],
  disabled:['معطّل','Disabled'], Bags:['حقائب','Bags'],Phones:['هواتف','Phones'],Wallets:['محافظ','Wallets'],
  Electronics:['إلكترونيات','Electronics'],Keys:['مفاتيح','Keys'],Clothing:['ملابس','Clothing'],Other:['أخرى','Other'],
  auth:['تسجيل الدخول','Sign in'],register:['إنشاء حساب','Create account'],activity:['نشاط الحساب','Account activity'],
  report:['إنشاء بلاغ','Create a report'], reportLost:['بلاغ عن غرض مفقود','Report a lost item'],reportFound:['بلاغ عن غرض معثور عليه','Report a found item'],
  logout:['تسجيل الخروج','Sign out'], language:['لغة الواجهة','Interface language'],save:['حفظ التغييرات','Save changes']
};
const n = key => names[key] ? t(...names[key]) : String(key ?? '');
const links = [
  ['home','home','/'],['browse','search','/browse'],['reportLost','edit','/report/lost'],['reportFound','box','/report/found'],
  ['guide','guide','/guide'],['dashboard','home','/dashboard'],['reports','reports','/dashboard/reports'],['matches','match','/matches'],
  ['saved','saved','/saved'],['messages','message','/messages'],['notifications','bell','/notifications'],['profile','user','/profile'],
  ['settings','settings','/settings'],['admin','chart','/admin'],['adminItems','bag','/admin/items'],['adminReports','reports','/admin/reports'],
  ['users','users','/admin/users'],['analytics','chart','/admin/analytics']
];
iconPaths.guide = '<path d="M3 4q5-2 9 1 4-3 9-1v15q-5-2-9 1-4-3-9-1zM12 5v15"/>';
function brand() {
  return `<a class="brand" href="/" aria-label="${n('home')}"><img src="/assets/brand-pin.png" width="36" height="44" alt=""><span>Foundit</span></a>`;
}
function avatar(user, size = '') {
  const contents = user.avatarUrl ? `<img src="${e(user.avatarUrl)}" alt="">` : e((user.fullName || '?').trim().slice(0,1));
  return `<span class="avatar ${size}">${contents}</span>`;
}
function a(href,label,glyph='',style='btn') {
  return `<a class="${style}" href="${e(href)}">${glyph ? icon(glyph) : ''}${e(label)}</a>`;
}
const btn = (label,glyph='',style='btn primary') => `<button type="submit" class="${style}">${glyph ? icon(glyph) : ''}${e(label)}</button>`;
const head = (title,lead='',action='') => `<header class="page-head"><div><h1>${e(title)}</h1>${lead ? `<p>${e(lead)}</p>` : ''}</div>${action}</header>`;
function empty(glyph, title, body='', action='') {
  return `<div class="empty"><span class="empty-icon">${icon(glyph)}</span><h2>${e(title)}</h2>${body ? `<p>${e(body)}</p>` : ''}${action}</div>`;
}
function storeSession(value) {
  session = value;
  if (value) localStorage.setItem('foundit-session',JSON.stringify(value));
  else localStorage.removeItem('foundit-session');
}
function mergeUser(value) {
  Object.assign(session.user, value);
  storeSession(session);
  if (value.language) setLanguage(value.language);
}
function notice(message, isError=false) {
  const el = $('#toast');
  el.textContent = message;
  el.className = isError ? 'shown error' : 'shown';
  clearTimeout(notice.timer);
  notice.timer = setTimeout(() => el.className = '',isError ? 11000 : 5500);
}
function flash(message, isError=false) {
  sessionStorage.setItem('foundit-flash',JSON.stringify({message,isError}));
}
function go(path) { location.assign(path); }
function signInPath() {
  return '/auth?next=' + encodeURIComponent(location.pathname + location.search);
}
function serverError(status, detail, path) {
  const errors = {
    'An account with this email already exists.':'يوجد حساب مسجل بهذا البريد الإلكتروني.',
    'Current password is incorrect.':'كلمة المرور الحالية غير صحيحة.',
    'Enter a valid name and email address.':'تحقق من الاسم والبريد الإلكتروني.',
    'Choose a valid category.':'اختر فئة صحيحة للغرض.',
    'Name must be between 2 and 150 characters.':'يجب أن يكون الاسم بين حرفين و١٥٠ حرفًا.',
    'This match can no longer be claimed.':'أُغلق طلب الاسترداد الخاص بهذه المطابقة.',
    'Choose one of your active lost reports and an active found report.':'اختر بلاغًا نشطًا لكل من الغرض المفقود والمعثور عليه.'
  };
  if (detail && lang === 'en') return detail;
  if (errors[detail]) return errors[detail];
  if (/72 bytes/.test(detail)) return t('استخدم كلمة مرور من ٨ أحرف على الأقل ولا تتجاوز ٧٢ بايت.','Use at least 8 characters and at most 72 bytes.');
  if (status === 401) return path === '/auth/login' ? t('تحقق من البريد الإلكتروني وكلمة المرور.','Check your email address and password.') : t('سجّل الدخول للمتابعة.','Sign in to continue.');
  if (status === 403) return t('لا يملك حسابك صلاحية تنفيذ هذا الإجراء.','Your account does not have permission for this action.');
  if (status === 404) return t('تعذّر العثور على العنصر المطلوب.','The requested item could not be found.');
  if (status === 413) return t('الملف أكبر من الحجم المسموح.','The file exceeds the upload limit.');
  if (status === 409) return t('تغيّرت حالة هذا العنصر. أعد تحميل الصفحة وحاول مجددًا.','This item has changed. Reload and try again.');
  if (status === 400 || status === 422) return t('تحقق من الحقول المطلوبة وصيغة الملفات ثم أعد المحاولة.','Check the required fields and file format, then try again.');
  return t('تعذّر إكمال الطلب. أعد المحاولة بعد قليل.','The request could not be completed. Please try again.');
}
async function api(path, options={}) {
  const headers = new Headers(options.headers || {});
  if (session && !headers.has('Authorization')) headers.set('Authorization','Bearer ' + session.token);
  let body = options.body;
  if (body && !(body instanceof FormData)) {
    headers.set('Content-Type','application/json');
    body = JSON.stringify(body);
  }
  let res;
  try { res = await fetch('/api'+path,{...options,headers,body,cache:'no-store'}); }
  catch { throw new Error(t('تعذّر الاتصال بالموقع. تحقق من اتصالك ثم أعد المحاولة.','Cannot connect. Check your internet connection and try again.')); }
  if (res.status === 204) return null;
  const data = await res.json().catch(() => null);
  if (!res.ok) {
    if (res.status === 401 && session && path !== '/auth/login') {
      storeSession(null);
      location.replace(signInPath());
    }
    const err = new Error(serverError(res.status, typeof data?.error === 'string' ? data.error : '', path));
    err.status = res.status;
    throw err;
  }
  return data;
}
function shell() {
  const path = location.pathname.replace(/\/$/,'') || '/';
  const active = (dest) => dest === path || (dest === '/messages' && path.startsWith('/messages/')) || (dest === '/dashboard' && path === '/dashboard/activity');
  const link = ([key,glyph,dest],withIcon=true) => `<a href="${dest}"${active(dest) ? ' class="current" aria-current="page"' : ''}>${withIcon ? icon(glyph) : ''}${e(n(key))}</a>`;
  const menuLinks = links.filter(([key]) => session?.user.isAdmin || !['admin','adminItems','adminReports','users','analytics'].includes(key));
  const utility = (key,glyph,dest) => `<a class="icon-btn${active(dest) ? ' current' : ''}" href="${dest}" title="${n(key)}" aria-label="${n(key)}"${active(dest) ? ' aria-current="page"' : ''}>${icon(glyph)}</a>`;
  $('#app').innerHTML = `<a class="skip" href="#main">${t('انتقل إلى المحتوى','Skip to content')}</a>
  <header class="site-header"><div class="header-inner"><button id="menu-open" class="icon-btn" aria-controls="drawer" aria-expanded="false" aria-label="${t('فتح القائمة','Open menu')}">${icon('menu')}</button>${brand()}
  <nav class="primary-nav" aria-label="${t('التنقل الرئيسي','Main navigation')}">${[links[0],links[1],links[4]].map(row=>link(row,false)).join('')}</nav>
  <div class="header-actions">${session ? `${utility('settings','settings','/settings')}${utility('notifications','bell','/notifications')}<a class="avatar-link" href="/profile" aria-label="${n('profile')}" title="${n('profile')}">${avatar(session.user)}</a>` : `${a('/auth',n('auth'),'user','btn outline compact')}`}</div></div></header>
  <dialog id="drawer" aria-labelledby="menu-title"><div class="drawer-head"><h2 id="menu-title">${t('القائمة','Menu')}</h2><button class="icon-btn" id="menu-close" aria-label="${t('إغلاق القائمة','Close menu')}">${icon('close')}</button></div>
  <nav class="drawer-links">${menuLinks.map(row=>link(row)).join('')}</nav><div class="drawer-end">${session ? a('/settings',n('language'),'settings','drawer-action') + `<button class="drawer-action danger-ink" data-logout>${icon('logout')}${n('logout')}</button>` : `<button class="drawer-action" id="guest-lang">${t('English','العربية')}</button>`}</div></dialog>
  <main id="main" class="page" tabindex="-1"><div class="loading" role="status">${t('جارٍ التحميل…','Loading…')}</div></main>
  <footer class="footer">${brand()}<span>${t('المفقودات والمعثورات','Lost and found')}</span><a href="/guide">${n('guide')}</a></footer>`;
  const drawer = $('#drawer'), opener = $('#menu-open');
  let closeTimer;
  opener.onclick = () => { clearTimeout(closeTimer); drawer.showModal(); drawer.classList.add('open'); opener.setAttribute('aria-expanded','true'); document.body.classList.add('menu-open'); };
  function closeMenu() {
    drawer.classList.remove('open');
    opener.setAttribute('aria-expanded','false');
    closeTimer = setTimeout(()=>drawer.close(),matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 190);
  }
  drawer.onclose = () => { document.body.classList.remove('menu-open'); opener.focus(); };
  $('#menu-close').onclick = closeMenu;
  drawer.oncancel = event => {event.preventDefault();closeMenu();};
  drawer.onclick = event => { if(event.target===drawer && (event.clientX<drawer.getBoundingClientRect().left || event.clientX>drawer.getBoundingClientRect().right)) closeMenu(); };
  if ($('#guest-lang')) $('#guest-lang').onclick = () => {setLanguage(lang==='ar'?'en':'ar');location.reload();};
}
function page(title, html, extra='') {
  document.title = title + ' | Foundit';
  const main = $('#main');
  main.className = 'page ' + extra;
  main.innerHTML = html;
}
function showError(error) {
  const title=t('تعذّر فتح الصفحة','Could not load this page');
  page(title,empty('reports',title,error.message,`<button class="btn outline" onclick="location.reload()">${t('إعادة المحاولة','Try again')}</button>`));
}
function busy(button, message=t('جارٍ الحفظ…','Saving…')) {
  const original = button.innerHTML;
  button.disabled=true;button.textContent=message;
  return () => {button.disabled=false;button.innerHTML=original;};
}
function handleForm(id, action, busyLabel) {
  const form = $(id);
  form.onsubmit = async event => {
    event.preventDefault();
    if (form.dataset.submitting === 'true') return;
    const button = form.querySelector('[type=submit]');
    form.dataset.submitting='true';
    const restore = busy(button,busyLabel);
    const output = form.querySelector('.form-error');
    if(output) output.textContent='';
    try {await action(form,new FormData(form));}
    catch(error) {if(output) output.textContent=error.message; else notice(error.message,true);}
    finally {restore();delete form.dataset.submitting;}
  };
}
const formError = '<p class="form-error" role="alert"></p>';
document.addEventListener('invalid', event => {
  const field=event.target;
  if (!field.validity || field.validity.customError) return;
  const v=field.validity;
  let message=t('تحقق من القيمة المدخلة.','Check the value entered.');
  if(v.valueMissing) message=t('أكمل هذا الحقل للمتابعة.','Complete this field to continue.');
  else if(v.typeMismatch && field.type==='email') message=t('أدخل بريدًا إلكترونيًا صحيحًا.','Enter a valid email address.');
  else if(v.tooShort) message=t(`أدخل ${number(field.minLength)} أحرف على الأقل.`,`Enter at least ${field.minLength} characters.`);
  field.setCustomValidity(message);
},true);
document.addEventListener('input',event=>event.target.setCustomValidity?.(''));
document.addEventListener('change',event=>event.target.setCustomValidity?.(''));
function signOut() { storeSession(null); flash(t('تم تسجيل الخروج.','Signed out.')); go('/'); }
document.addEventListener('click',event=>{if(event.target.closest('[data-logout]')) signOut();});
function savedIds() { const ids=stored('foundit-saved',[]); return Array.isArray(ids)?ids.map(Number):[]; }
function favorite(report) {
  const on=savedIds().includes(Number(report.id)), label=on?t('إلغاء الحفظ','Remove from saved'):t('حفظ البلاغ','Save report');
  return `<button class="icon-btn favorite${on?' on':''}" data-save="${Number(report.id)}" title="${label}" aria-label="${label}" aria-pressed="${on}">${icon('heart')}</button>`;
}
document.addEventListener('click', event => {
  const button = event.target.closest('[data-save]');
  if(!button) return;
  const id=Number(button.dataset.save),ids=savedIds(),on=!ids.includes(id);
  localStorage.setItem('foundit-saved',JSON.stringify(on?[...ids,id]:ids.filter(x=>x!==id)));
  button.outerHTML=favorite({id});
  notice(on?t('حُفظ البلاغ في قائمتك.','Report saved.'):t('أُزيل البلاغ من المحفوظات.','Report removed from saved items.'));
  if(location.pathname==='/saved') renderSaved().catch(showError);
});
function photo(report) {
  const img=report.images?.[0];
  return img ? `<img loading="lazy" src="${e(img.url)}" alt="${e(report.itemName)}">` : `<span class="photo-blank">${icon('box')}<small>${t('بدون صورة','No photo')}</small></span>`;
}
function tag(value) {return `<span class="tag ${e(value)}">${e(n(value))}</span>`;}
function card(report, imageScore=null) {
  const dest='/item/'+Number(report.id);
  return `<article class="item-card"><div class="card-media"><a href="${dest}" aria-label="${e(report.itemName)}">${photo(report)}</a>${tag(report.reportType)}${favorite(report)}</div>
  <div class="card-copy"><div class="meta">${e(n(report.categoryName || 'Other'))} · ${e(date(report.eventDate))}</div><h3><a dir="auto" href="${dest}">${e(report.itemName)}</a></h3>
  ${report.locationText ? `<p class="inline-icon">${icon('map')}<bdi>${e(report.locationText)}</bdi></p>` : ''}
  ${imageScore!==null?`<p>${t('تشابه الصور','Image similarity')} <b>${number(imageScore,1)}%</b></p>`:''}
  <a class="text-link" href="${dest}">${t('عرض البلاغ','View report')}${icon('arrow')}</a></div></article>`;
}
