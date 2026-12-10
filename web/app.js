
// Render public pages and report workflows using the shared UI helpers.
const query = new URLSearchParams(location.search);
function safeNext(){
  const next = query.get('next') || '/dashboard';
  try {const u = new URL(next,location.origin); return u.origin===location.origin && /^\/(?!\/)/.test(next) && !u.pathname.startsWith('/auth') ? u.pathname+u.search : '/dashboard';}
  catch {return '/dashboard';}
}
async function renderHome() {
  page(n('home'),`<section class="hero"><div class="hero-copy"><div class="kicker">${icon('map')}${t('مجتمع المفقودات والمعثورات','Community lost & found')}</div>
  <h1>${t('كل غرض له حكاية.','Every item has a story.')}<br><em>${t('لنُعِده إلى صاحبه.','Let’s bring it home.')}</em></h1>
  <p>${t('فقدت شيئًا أو عثرت عليه؟ صِف الغرض في بلاغ، وراجع الأغراض المشابهة وتواصل مع صاحب البلاغ.','Lost something or found it? Describe the item, review similar reports and get in touch with the person who posted it.')}</p>
  <div class="actions">${a('/report/lost',n('report'),'edit','btn primary')}${a('/browse',n('browse'),'search','btn outline')}</div></div><div class="hero-art" aria-hidden="true"></div></section>
  <section class="home-tools"><div class="section-heading"><h2>${t('كيف يمكننا مساعدتك؟','How can we help?')}</h2>${a('/guide',n('guide'),'guide','text-link')}</div>
  <div class="action-grid">${[
    ['edit','/report/lost',t('فقدت غرضًا','I lost an item'),t('اذكر لونه وعلاماته المميزة ليبدأ البحث عن بلاغ مشابه.','Describe its colour and identifying marks to look for a similar report.')],
    ['box','/report/found',t('عثرت على غرض','I found an item'),t('انشر وصفًا لما عثرت عليه ليسهل على صاحبه التعرّف عليه.','Post a description of what you found so its owner can recognise it.')],
    ['match','/matches',t('مراجعة المطابقات','Review matches'),t('قارن تفاصيل البلاغات المقترحة قبل التواصل أو طلب الاسترداد.','Compare suggested reports before starting a conversation or a claim.')]
  ].map(([g,url,h,p])=>`<a class="action-card" href="${url}"><span class="tile-icon">${icon(g)}</span><h3>${h}</h3><p>${p}</p><span class="go">${icon('arrow')}</span></a>`).join('')}</div></section>
  <section class="home-stats"><h2>${t('المجتمع بالأرقام','Community activity')}</h2><div id="public-stats" role="status">${t('جارٍ تحميل الإحصاءات…','Loading activity…')}</div></section>`, 'home');
  try {
    const stats=await api('/stats/public');
    $('#public-stats').innerHTML = [['lostReports',t('بلاغات مفقودات','Lost reports')],['foundReports',t('بلاغات معثورات','Found reports')],['reunitedItems',t('أغراض أُعيدت','Items returned')]].map(([key,label])=>`<div><strong>${number(stats[key])}</strong><span>${label}</span></div>`).join('');
  } catch(error){ $('#public-stats').textContent=error.message; }
}
function renderGuide() {
  const steps=[
    ['user',t('إنشاء حساب وتسجيل الدخول','Create an account or sign in'),t('اختر «إنشاء حساب»، ثم أدخل اسمك وبريدك الإلكتروني وكلمة مرور من ثمانية أحرف على الأقل. يمكنك بعدها تسجيل الدخول بنفس البريد وكلمة المرور. تصفّح البلاغات متاح للجميع.','Choose Create account, enter your name and email, and set a password of at least eight characters. Sign in with the same email and password. Everyone can browse reports.'),'/auth',n('auth')],
    ['edit',t('الإبلاغ عن مفقود أو معثور عليه','Report a lost or found item'),t('اختر نوع البلاغ حسب ما حدث، ثم أضف اسم الغرض وفئته وتاريخ الفقد أو العثور. اكتب وصفًا من عشرة أحرف على الأقل، وراجع التفاصيل قبل النشر.','Choose lost or found, then add the item name, category and date. Write a description of at least ten characters and review the details before posting.'),'/report/lost',n('report')],
    ['search',t('كتابة وصف يمكن التعرّف عليه','Write a recognisable description'),t('اذكر النوع واللون والماركة وعلامة فارقة. مثلًا «حقيبة ظهر كحلية، بسحّاب نحاسي وبقعة حبر على الجيب الأمامي». تُقارَن الأوصاف حتى لو اختلفت صياغتها.','Include the type, colour, brand and a distinctive detail. For example, “Navy backpack with a brass zip and an ink stain on the front pocket.” Descriptions can match even when their wording differs.')],
    ['image',t('إضافة صورة اختيارية','Add an optional photo'),t('يمكنك إرسال البلاغ بالوصف وحده. إذا توفرت صور للبلاغين، تساعد مقارنة الصور في ترتيب الاقتراحات إلى جانب الوصف.','A description is enough to submit a report. When both reports have photos, visual evidence helps rank the suggestions alongside the description.')],
    ['map',t('مشاركة الموقع أو تخطّيها','Share or skip location'),t('يمكنك كتابة اسم المكان أو اختيار «استخدام موقعي» في البلاغ. بعد اختيارك يطلب المتصفح إذن الموقع. عند الموافقة ستظهر الإحداثيات في البلاغ المنشور. يمكنك حذفها قبل الإرسال، أو ترك الموقع فارغًا ومتابعة المطابقة بالوصف.','Type a place or choose Use my location in the report. Your browser then asks permission. If you agree, the published report will show the coordinates. Remove them before posting or leave location blank to continue matching by description.')],
    ['match',t('مراجعة اقتراح والتواصل','Review a suggestion and get in touch'),t('افتح «المطابقات» وقارن الوصفين ونسبة التقارب وسبب الاقتراح. إذا بدا الغرض لك، افتح بلاغ المعثور عليه وأرسل طلب استرداد مرتبطًا ببلاغك المفقود. عندها تفتح المحادثة للطرفين. بعد التسليم يستطيع من عثر على الغرض تأكيد إعادته.','Open Matches and compare the descriptions, similarity score and reason. If the item looks like yours, open the found report and send a claim linked to your lost report. Both parties can then message each other. After the handover, the finder can confirm the return.'),'/matches',n('matches')],
    ['settings',t('تغيير الصورة واللغة','Change your photo and language'),t('من الإعدادات اختر صورة شخصية وارفعها. لتغيير اللغة، اختر العربية أو الإنجليزية واحفظ تفضيلاتك. من الصفحة نفسها يمكنك تعديل إشعاراتك، ومشاركة الموقع، وكلمة المرور.','Open Settings, choose a profile photo and upload it. Select Arabic or English and save your preferences. The same page includes notifications, location sharing and password changes.'),'/settings',n('settings')]
  ];
  page(n('guide'),head(n('guide'),t('من أول بلاغ إلى تسليم الغرض، اتبع الخطوات المناسبة لك.','From your first report to handing an item back, find the steps you need.'))+`<div class="guide-list">${steps.map(([g,h,p,url,label])=>`<section class="guide-step"><span class="tile-icon">${icon(g)}</span><div><h2>${h}</h2><p>${p}</p>${url?a(url,label,'arrow','text-link'):''}</div></section>`).join('')}</div>`,'narrow');
}
function renderAuth(register){
  const next=safeNext(),title=n(register?'register':'auth');
  if(session){location.replace(next);return;}
  page(title,`<div class="auth-layout"><section class="auth-intro"><img src="/assets/world-mark.png" width="76" height="76" alt=""><h1>${t('كل مساعدة تقرّب غرضًا من صاحبه.','Every helping hand brings an item closer to home.')}</h1><p>${t('تابع بلاغاتك ومطابقاتك ورسائلك في حساب واحد.','Keep your reports, possible matches and conversations together.')}</p></section>
  <section class="auth-card"><h2>${title}</h2><form id="auth-form" class="stack">${register?`<label>${t('الاسم الكامل','Full name')}<input name="fullName" required minlength="2" maxlength="150" autocomplete="name"></label>`:''}
  <label>${t('البريد الإلكتروني','Email address')}<input name="email" type="email" required maxlength="254" dir="ltr" autocomplete="email" placeholder="name@example.com"></label>
  ${register?`<label>${t('رقم الهاتف (اختياري)','Phone number (optional)')}<input type="tel" name="phone" maxlength="30" dir="ltr" autocomplete="tel"></label>`:''}
  <label>${t('كلمة المرور','Password')}<input name="password" type="password" required minlength="${register?8:1}" autocomplete="${register?'new-password':'current-password'}">${register?`<small>${t('ثمانية أحرف على الأقل.','At least eight characters.')}</small>`:''}</label>
  ${formError}${btn(title,'arrow')}</form><p class="auth-switch">${register?t('لديك حساب؟','Already have an account?'):t('تستخدم فاونديت لأول مرة؟','New to Foundit?')} ${a((register?'/auth':'/auth/register')+'?next='+encodeURIComponent(next),n(register?'auth':'register'),'','text-link')}</p></section></div>`);
  handleForm('#auth-form',async(form,data)=>{
    const result=await api(register?'/auth/register':'/auth/login',{method:'POST',body:Object.fromEntries(data)});
    const me=await api('/auth/me',{headers:{Authorization:'Bearer '+result.token}});
    const chosen=lang;
    storeSession({...result,user:{...result.user,...me}});
    if(register && chosen!==me.language) {
      try {mergeUser(await api('/auth/me',{method:'PUT',body:{fullName:me.fullName,phone:me.phone,language:chosen}}));}
      catch {setLanguage(me.language);}
    } else setLanguage(me.language || chosen);
    flash(register?t('تم إنشاء حسابك.','Your account is ready.'):t('تم تسجيل الدخول.','You are signed in.'));
    location.replace(next);
  },t('جارٍ المتابعة…','Please wait…'));
}

async function renderBrowse() {
  const categories=await api('/categories');
  const type=['lost','found'].includes(query.get('type'))?query.get('type'):'all';
  const category=query.get('category')||'',sort=query.get('sort')==='oldest'?'oldest':'newest',search=query.get('q')||'';
  const tabs=['all','lost','found'].map(value=>{const q=new URLSearchParams(query);q.set('type',value);return `<a class="${type===value?'current':''}" href="/browse?${e(q)}"${value===type?' aria-current="page"':''}>${value==='all'?t('الكل','All'):n(value)}</a>`;}).join('');
  page(n('browse'),head(n('browse'),t('ابحث في بلاغات المفقودات والمعثورات حسب الوصف أو المكان.','Search lost and found reports by description or place.'),a('/report/lost',n('report'),'edit','btn primary'))+`
  <form id="filters" class="filters" method="get" action="/browse"><input type="hidden" name="type" value="${type}"><label class="search-label">${t('بحث','Search')}<input type="search" name="q" value="${e(search)}" placeholder="${t('مثال: حقيبة زرقاء، محطة القطار','e.g. blue bag, train station')}"></label>
  <label>${t('الفئة','Category')}<select name="category"><option value="">${t('كل الفئات','All categories')}</option>${categories.map(c=>`<option value="${e(c.name)}"${category===c.name?' selected':''}>${e(n(c.name))}</option>`).join('')}</select></label>
  <label>${t('الترتيب','Order')}<select name="sort"><option value="newest">${t('الأحدث أولًا','Newest first')}</option><option value="oldest"${sort==='oldest'?' selected':''}>${t('الأقدم أولًا','Oldest first')}</option></select></label>${btn(t('بحث','Search'),'search')}</form>
  <details class="photo-search"><summary>${icon('image')}${t('البحث بصورة','Search by photo')}</summary><form id="photo-form" class="actions"><label>${t('صورة للبحث في بلاغات المعثورات','Photo to search found reports')}<input type="file" name="image" required accept="image/jpeg,image/png,image/webp"></label>${btn(t('ابحث عن صور مشابهة','Find similar photos'),'search','btn outline')}</form></details>
  <div class="results-bar"><nav class="tabs" aria-label="${t('نوع البلاغ','Report type')}">${tabs}</nav><span id="results-count" role="status"></span></div><div id="results-grid" class="item-grid"></div><div class="center"><button class="btn outline" id="more-results" hidden>${t('عرض المزيد','Show more')}</button></div>`);
  const grid=$('#results-grid'), count=$('#results-count'), more=$('#more-results');
  let offset=0,request=0;
  async function loadMore() {
    const epoch=++request;
    const paging=new URLSearchParams({type,sort,skip:String(offset),take:'25'});
    if(category) paging.set('category',category);
    if(search) paging.set('q',search);
    const restore=busy(more,t('جارٍ التحميل…','Loading…'));
    count.textContent=t('جارٍ تحميل البلاغات…','Loading reports…');
    try {
      const rows=await api('/reports?'+paging);
      if(epoch!==request) return;
      const items=rows.slice(0,24);
      if(!offset) grid.innerHTML='';
      grid.insertAdjacentHTML('beforeend',items.map(item=>card(item)).join(''));
      offset+=items.length;
      if(!offset) grid.innerHTML=empty('search',t('لا توجد بلاغات مطابقة','No reports found'),t('جرّب تغيير عبارة البحث أو الفئة.','Try a different search or category.'));
      count.textContent=t(`البلاغات المعروضة: ${number(offset)}`,`Reports shown: ${number(offset)}`);
      more.hidden=rows.length<=24;
    } catch(error){if(epoch===request){count.textContent=error.message;more.hidden=false;}}
    finally {restore();}
  }
  more.onclick=loadMore;
  handleForm('#photo-form',async(form,data)=>{
    const thisRequest=++request;more.hidden=true;grid.innerHTML='';
    count.textContent=t('جارٍ البحث في صور المعثورات…','Searching found-item photos…');
    try {
      const matches=await api('/search/image',{method:'POST',body:data});
      if(thisRequest!==request)return;
      grid.innerHTML=matches.length?matches.map(x=>card(x.report,x.similarityPercent)).join(''):empty('image',t('لم نعثر على صور قريبة','No similar photos found'));
      count.textContent=t(`اقتراحات بالصور: ${number(matches.length)}`,`Photo suggestions: ${number(matches.length)}`);
    }catch(error){if(thisRequest===request)count.textContent=error.message;}
  },t('جارٍ البحث…','Searching…'));
  await loadMore();
}
async function renderDetail(id){
  const report=await api('/reports/'+id),owner=session?.user && Number(report.userId)===Number(session.user.id);
  const coords=report.latitude!=null && report.longitude!=null ? `${report.latitude}, ${report.longitude}` : '';
  const facts=[
    [t('الفئة','Category'),n(report.categoryName||'Other')],[t('التاريخ','Date'),date(report.eventDate)],
    [t('المكان','Place'),report.locationText || t('غير محدد','Not shared')],[t('صاحب البلاغ','Reported by'),report.ownerName],
    [t('الحالة','Status'),n(report.status)]
  ];
  if(coords)facts.push([t('إحداثيات الموقع','Location coordinates'),coords]);
  const canClaim=report.reportType==='found' && !owner && !['closed','returned'].includes(report.status);
  page(report.itemName,`${a('/browse',n('browse'),'back','text-link back-link')}<article class="detail-grid">
  <div class="detail-media"><div class="large-photo">${photo(report)}${favorite(report)}</div>${report.images?.length>1?`<div class="gallery">${report.images.map((img,i)=>`<button type="button" data-photo="${e(img.url)}" aria-label="${t('عرض الصورة','Show photo')} ${i+1}"><img src="${e(img.url)}" alt=""></button>`).join('')}</div>`:''}</div>
  <div class="detail-info">${tag(report.reportType)}<h1 dir="auto">${e(report.itemName)}</h1><p class="description" dir="auto">${e(report.description||t('لم يُضف وصف لهذا البلاغ.','No description was supplied.'))}</p>
  <dl class="facts">${facts.map(([k,v])=>`<div><dt>${k}</dt><dd><bdi>${e(v)}</bdi></dd></div>`).join('')}</dl>
  ${canClaim?`<section class="claim"><h2>${t('هل هذا غرضك؟','Is this your item?')}</h2><p>${t('اربط طلب الاسترداد ببلاغك المفقود لتبدأ محادثة مع من عثر عليه.','Link a claim to your lost report to talk to the finder.')}</p>
  ${session?`<div id="claim-form-wrap" role="status">${t('جارٍ تحميل بلاغاتك…','Loading your reports…')}</div>`:a(signInPath(),n('auth'),'user','btn primary')}</section>`:''}</div></article>`);
  document.querySelectorAll('[data-photo]').forEach(b=>b.onclick=()=>$('.large-photo img').src=b.dataset.photo);
  if(canClaim && session){
    const dest=$('#claim-form-wrap');
    try{
      const lost=(await api('/reports/mine?type=lost')).filter(r=>!['closed','returned'].includes(r.status));
      dest.innerHTML=lost.length?`<form id="claim-form" class="stack"><label>${t('بلاغك المفقود','Your lost report')}<select name="lost" required><option value="">${t('اختر بلاغًا','Choose a report')}</option>${lost.map(x=>`<option value="${Number(x.id)}">${e(x.itemName)} · ${e(date(x.eventDate))}</option>`).join('')}</select></label>${formError}${btn(t('إرسال طلب استرداد','Send claim'),'message')}</form>`:a('/report/lost',n('reportLost'),'edit','btn outline');
      if(lost.length)handleForm('#claim-form',async(form,data)=>{const result=await api('/matches/claim',{method:'POST',body:{lostReportId:Number(data.get('lost')),foundReportId:Number(id)}});flash(t('أُرسل طلب الاسترداد.','Claim sent.'));go('/messages/'+result.matchId);});
    } catch(error){dest.textContent=error.message;}
  }
}
async function renderReport(type){
  const [categories,me]=await Promise.all([api('/categories'),api('/auth/me')]);
  mergeUser(me);
  const found=type==='found',title=n(found?'reportFound':'reportLost');
  const languageDate=new Date(),today=new Date(languageDate.getTime()-languageDate.getTimezoneOffset()*60000).toISOString().slice(0,10);
  const geoCopy=t('ستظهر الإحداثيات في البلاغ المنشور لتوضيح مكان الفقد أو العثور. يمكنك تخطي هذه الخطوة، وتستمر المطابقة بالوصف.','Coordinates are visible on the published report and help identify where the item went missing or was found. Skip this step to match by description alone.');
  page(title,head(title,t('ابدأ بوصف يميّز الغرض. يمكنك إضافة صورة أو موقع إذا رغبت.','Start with a distinctive description. You can add photos or a location if you wish.'))+`
  <nav class="tabs report-tabs" aria-label="${t('نوع البلاغ','Report type')}">${['lost','found'].map(v=>`<a href="/report/${v}"${v===type?' class="current" aria-current="page"':''}>${n(v)}</a>`).join('')}</nav>
  <form id="wizard-form" class="stack panel"><h2>${t('تفاصيل الغرض','Item details')}</h2><div class="two"><label>${t('اسم الغرض','Item name')}<input name="itemName" required minlength="2" maxlength="150" dir="auto"></label>
  <label>${t('الفئة','Category')}<select name="categoryId" required><option value="">${t('اختر فئة','Choose a category')}</option>${categories.map(c=>`<option value="${Number(c.id)}">${e(n(c.name))}</option>`).join('')}</select></label></div>
  <label>${t('وصف الغرض','Item description')}<textarea name="description" required minlength="10" maxlength="4000" rows="4" dir="auto" placeholder="${t('مثال: محفظة جلدية بنية تحمل حرفين على الغلاف.','Example: brown leather wallet with two initials on the cover.')}"></textarea><small>${t('اكتب عشرة أحرف على الأقل. يساهم اللون والماركة والعلامات الفارقة في اقتراح أغراض مشابهة.','Write at least ten characters. Colour, brand and distinctive details help identify similar items.')}</small></label>
  <label>${t('صور الغرض (اختياري)','Item photos (optional)')}<input name="images" type="file" multiple accept="image/jpeg,image/png,image/webp"><small>${t('حتى ٨ صور بصيغة JPG أو PNG أو WEBP، بحد أقصى ٥ ميغابايت للصورة.','Up to 8 JPG, PNG or WEBP files, up to 5 MB each.')}</small></label>
  <h2 class="section-rule">${t('الوقت والمكان','When and where')}</h2><div class="two"><label>${found?t('تاريخ العثور','Date found'):t('تاريخ الفقد','Date lost')}<input type="date" name="eventDate" required max="${today}" value="${today}"></label>
  <label>${t('اسم المكان (اختياري)','Place name (optional)')}<input name="locationText" maxlength="255" dir="auto"></label></div>
  <div class="geo"><h3>${t('الموقع الجغرافي (اختياري)','Device location (optional)')}</h3><p>${geoCopy}</p><div class="actions"><button type="button" class="btn outline compact" id="use-location">${icon('map')}${t('استخدام موقعي','Use my location')}</button><button type="button" class="btn outline compact" id="remove-location" hidden>${t('إزالة الموقع','Remove location')}</button></div>
  <p aria-live="polite" id="geo-status"></p><div id="geo-consent" hidden><p>${t('مشاركة الموقع معطّلة في إعداداتك. هل ترغب في تفعيل الخيار وطلب إذن المتصفح لهذا البلاغ؟ ستختار يدويًا في كل بلاغ جديد.','Location sharing is off in Settings. Enable it and request browser permission for this report? Each new report still needs a separate click.')}</p>
  <div class="actions"><button type="button" id="enable-location" class="btn outline compact">${t('تفعيل وطلب موقعي','Enable and request location')}</button><button type="button" class="btn plain compact" id="skip-location">${t('تخطي','Skip')}</button></div></div></div>
  ${formError}${btn(t('نشر البلاغ','Publish report'),'arrow')}</form>`,'narrow');
  let coords=null,geoEpoch=0;
  const status=$('#geo-status'),use=$('#use-location'),remove=$('#remove-location'),consent=$('#geo-consent');
  function requestLocation(){
    const epoch=++geoEpoch;consent.hidden=true;
    if(!navigator.geolocation){status.textContent=t('الموقع غير متاح في هذا المتصفح. يمكنك نشر البلاغ الآن.','Location is unavailable in this browser. You can still publish the report.');return;}
    use.disabled=true;status.textContent=t('جارٍ طلب الموقع من المتصفح…','Requesting your location…');
    navigator.geolocation.getCurrentPosition(position=>{
      if(epoch!==geoEpoch)return;
      coords={latitude:Number(position.coords.latitude.toFixed(6)),longitude:Number(position.coords.longitude.toFixed(6))};
      status.textContent=t('الموقع المرفق: ','Attached coordinates: ')+coords.latitude+', '+coords.longitude;
      use.disabled=false;remove.hidden=false;
    },err=>{
      if(epoch!==geoEpoch)return;
      coords=null;use.disabled=false;remove.hidden=true;
      status.textContent=err.code===1?t('لم تسمح بالوصول إلى موقعك. يمكنك نشر البلاغ دون موقع.','Location permission was declined. You can publish without a location.'):t('تعذّر تحديد موقعك. يمكنك المتابعة أو إعادة المحاولة.','Your location could not be determined. Continue or try again.');
    },{timeout:12000,maximumAge:0});
  }
  use.onclick=()=>{if(session.user.allowLocation)requestLocation();else consent.hidden=false;};
  $('#skip-location').onclick=()=>{consent.hidden=true;use.focus();};
  $('#enable-location').onclick=async event=>{
    const restore=busy(event.currentTarget);
    try{mergeUser(await api('/auth/me',{method:'PUT',body:{fullName:me.fullName,phone:me.phone,allowLocation:true}}));requestLocation();}
    catch(error){status.textContent=error.message;}finally{restore();}
  };
  remove.onclick=()=>{++geoEpoch;coords=null;remove.hidden=true;use.disabled=false;status.textContent=t('أُزيل الموقع من البلاغ.','Location removed.');};
  handleForm('#wizard-form',async(form,data)=>{
    const description=String(data.get('description')).trim(), itemName=String(data.get('itemName')).trim();
    if(description.length<10 || itemName.length<2) throw new Error(t('أدخل اسمًا من حرفين على الأقل ووصفًا من عشرة أحرف بعد إزالة الفراغات.','Enter a name of at least two characters and a description of at least ten after trimming spaces.'));
    const files=Array.from(form.elements.images.files);
    if(files.length>8 || files.some(f=>f.size>5*1024*1024 || !/\.(?:jpe?g|png|webp)$/i.test(f.name)))throw new Error(t('تحقق من عدد الصور وصيغتها وحجمها.','Check the photo count, format and size.'));
    const report=await api('/reports',{method:'POST',body:{reportType:type,itemName,description,categoryId:Number(data.get('categoryId')),locationText:String(data.get('locationText')||'').trim(),eventDate:data.get('eventDate'),latitude:coords?.latitude??null,longitude:coords?.longitude??null}});
    let warning='';
    if(files.length){const imageData=new FormData();files.forEach(f=>imageData.append('images',f,f.name));try{await api('/reports/'+report.id+'/images',{method:'POST',body:imageData});}catch(error){warning=t('تعذّر رفع الصور. ','Photo upload failed. ')+error.message;}}
    flash(t('نُشر بلاغك. يمكنك مراجعة الاقتراحات في صفحة المطابقات.','Report published. Check Matches for suggestions.')+(warning?' '+warning:''),Boolean(warning));
    go('/item/'+report.id);
  },t('جارٍ نشر البلاغ…','Publishing report…'));
}

async function route(){
  const old=location.hash;
  if(old.startsWith('#/') && !old.startsWith('#//')){
    const next=old.slice(1);
    if(next==='/#how' || next==='/#about')location.replace(next==='/#how'?'/guide':'/');
    else {
      const url=new URL(next,location.origin);
      if(url.origin===location.origin)location.replace(url.pathname+url.search);
    }
    return;
  }
  const path=location.pathname.replace(/\/+$/,'')||'/';
  shell();
  const memo=sessionStorage.getItem('foundit-flash');
  if(memo){sessionStorage.removeItem('foundit-flash');try{const f=JSON.parse(memo);notice(f.message,f.isError);}catch{}}
  if(path==='/')return renderHome();
  if(path==='/guide')return renderGuide();
  if(path==='/browse')return renderBrowse();
  if(path==='/auth'||path==='/auth/register')return renderAuth(path.endsWith('/register'));
  if(/^\/item\/\d+$/.test(path))return renderDetail(path.split('/')[2]);
  const memberPage=links.some(row=>row[2]===path) || /^\/messages\/\d+$/.test(path) || path==='/dashboard/activity' || /^\/report\/(?:lost|found)\/[1-3]$/.test(path);
  if(!memberPage){
    const title=t('الصفحة غير موجودة','Page not found');
    return page(title,empty('search',title,t('اختر وجهتك من القائمة.','Choose a page from the menu.'),a('/',n('home'),'home','btn primary')));
  }
  if(!session){location.replace(signInPath());return;}
  if(path.startsWith('/report/'))return renderReport(path.split('/')[2]);
  if(path==='/dashboard'||path==='/dashboard/activity')return renderDashboard(path.endsWith('/activity'));
  if(path==='/dashboard/reports')return renderMyReports();
  if(path==='/matches')return renderMatches();
  if(path==='/saved')return renderSaved();
  if(path==='/notifications')return renderNotifications();
  if(path==='/messages'||path.startsWith('/messages/'))return renderMessages(path.split('/')[2]);
  if(path==='/profile'||path==='/settings')return renderAccount(path==='/settings');
  if(path.startsWith('/admin'))return renderAdmin(path);
}
window.addEventListener('pageshow',event=>{if(event.persisted)location.reload();});
route().catch(showError);
