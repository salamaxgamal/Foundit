
const changeProfile = patch => api('/auth/me',{method:'PUT',body:{fullName:session.user.fullName,phone:session.user.phone,...patch}});
function metrics(rows){
  return `<div class="metrics">${rows.map(([glyph,value,title,url])=>`<${url?'a':'div'}${url?` href="${url}"`:''} class="metric"><span class="tile-icon">${icon(glyph)}</span><div><strong>${number(value)}</strong><span>${e(title)}</span></div></${url?'a':'div'}>`).join('')}</div>`;
}
function reportRow(r,controls=''){
  return `<article class="list-row"><a href="/item/${Number(r.id)}" class="thumb-link" aria-label="${e(r.itemName)}">${photo(r)}</a><div class="list-info"><h3><a dir="auto" href="/item/${Number(r.id)}">${e(r.itemName)}</a></h3><p>${e(n(r.reportType))} · ${e(n(r.categoryName||'Other'))} · ${e(date(r.eventDate))}</p></div>${tag(r.status)}${controls}</article>`;
}
function notificationText(row){
  if(row.notificationType==='new_match'){
    const old=/^(.+) is visually similar to your (.+) report\.$/.exec(row.body);
    return [t('اقتراح مطابقة جديد','New match suggestion'),old?t(`راجع البلاغين «${old[1]}» و«${old[2]}».`,`Review “${old[1]}” and “${old[2]}”.`):row.body];
  }
  if(row.notificationType==='new_message')return [t('رسالة جديدة','New message'),t('وصلتك رسالة في محادثة طلب استرداد.','You received a message about a claimed item.')];
  if(row.title==='Your item was returned'){
    const item=/^The owner of (.+) confirmed the handover\.$/.exec(row.body)?.[1]||'';
    return [t('تم تسليم الغرض','Your item was returned'),t(`تم تأكيد تسليم الغرض ${item}.`,`The handover was confirmed for ${item}.`)];
  }
  if(row.title==='Someone is asking about your found item'){
    const items=/^A user says your (.+) may be their (.+)\.$/.exec(row.body);
    return [t('طلب استرداد جديد','New claim'),items?t(`يعتقد صاحب «${items[2]}» أن «${items[1]}» قد يكون غرضه.`,row.body):t('راجع تفاصيل طلب الاسترداد.','Review the claim details.')];
  }
  return lang==='en'?[row.title,row.body]:[t('تحديث البلاغ','Report update'),t('افتح التفاصيل لمراجعة التحديث.','Open the details to review this update.')];
}
function notificationRow(entry){
  const [title,body]=notificationText(entry),url=entry.notificationType==='new_match'?'/matches':entry.matchId?'/messages/'+entry.matchId:'/notifications';
  return `<a class="list-row notification" data-notification="${Number(entry.id)}" href="${url}"><span class="tile-icon">${icon(entry.notificationType==='new_message'?'message':'bell')}</span><div class="list-info"><h3>${e(title)}</h3><p><bdi>${e(body)}</bdi></p><small>${e(date(entry.createdAt))}</small></div>${entry.readAt?'':`<span class="unread">${t('جديد','New')}</span>`}</a>`;
}
document.addEventListener('click',async event=>{
  const link=event.target.closest('[data-notification]');
  if(!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey)return;
  event.preventDefault();
  try{await api('/notifications/'+link.dataset.notification+'/read',{method:'PATCH'});go(link.getAttribute('href'));}
  catch(error){notice(error.message,true);}
});
async function renderDashboard(all=false){
  const data=await api('/dashboard'),s=data.stats,title=n(all?'activity':'dashboard');
  const [reports,notifications] = all ? await Promise.all([api('/reports/mine'),api('/notifications')]) : [data.recentReports,data.notifications];
  let rows=[...reports.map(r=>[r.createdAt,reportRow(r)]),...notifications.map(x=>[x.createdAt,notificationRow(x)])].sort((a,b)=>new Date(b[0])-new Date(a[0]));
  if(!all)rows=rows.slice(0,5);
  page(title,head(title,all?'':t(`مرحبًا ${session.user.fullName}، هنا آخر المستجدات على بلاغاتك.`,`Welcome, ${session.user.fullName}. Here’s the latest on your reports.`),a('/report/lost',n('report'),'edit','btn primary'))+
  (all?'':metrics([['reports',s.myReports,n('reports'),'/dashboard/reports'],['match',s.potentialMatches,t('مطابقات محتملة','Potential matches'),'/matches'],['box',s.reunited,t('أغراض أُعيدت','Items returned'),'/matches']]))+
  `<section class="panel"><div class="section-heading"><h2>${t('آخر النشاط','Recent activity')}</h2>${!all?a('/dashboard/activity',t('عرض الكل','View all'),'arrow','text-link'):''}</div>${rows.map(x=>x[1]).join('')||empty('reports',t('لا يوجد نشاط حتى الآن','No activity yet'),t('ستظهر بلاغاتك ومطابقاتك ورسائلك هنا.','Your reports, matches and messages will appear here.'))}</section>`);
}
async function renderMyReports(){
  const reports=await api('/reports/mine');
  page(n('reports'),head(n('reports'),'',a('/report/lost',n('report'),'edit','btn primary'))+`<section class="panel">${reports.length?reports.map(r=>reportRow(r,`<div class="actions">${!['closed','returned'].includes(r.status)?`<button class="btn outline compact" data-close="${r.id}">${t('إغلاق البلاغ','Close report')}</button>`:''}<button class="btn quiet-danger compact" data-delete="${r.id}">${t('حذف','Delete')}</button></div>`)).join(''):empty('reports',t('لا توجد بلاغات بعد','No reports yet'),t('أنشئ أول بلاغ لك عن غرض مفقود أو معثور عليه.','Create your first lost or found item report.'))}</section>`);
  document.querySelectorAll('[data-close],[data-delete]').forEach(button=>button.onclick=async()=>{
    const remove=Boolean(button.dataset.delete),id=button.dataset.delete||button.dataset.close;
    const msg=remove?t('هل تريد حذف البلاغ وصوره نهائيًا؟','Permanently delete this report and its photos?'):t('هل تريد إغلاق البلاغ وإزالة صوره؟','Close this report and remove its photos?');
    if(!confirm(msg))return;
    const restore=busy(button);
    try{await api('/reports/'+id+(remove?'':'/status'),remove?{method:'DELETE'}:{method:'PATCH',body:{status:'closed'}});await renderMyReports();notice(remove?t('حُذف البلاغ.','Report deleted.'):t('أُغلق البلاغ.','Report closed.'));}
    catch(error){notice(error.message,true);} finally{restore();}
  });
}
function matchEvidence(match){
  if(!match.matchReason)return '';
  const lost=match.lostReport,found=match.foundReport;
  const reason={
    description:t('تقارب في معنى الوصفين.','The descriptions are similar in meaning.'),
    description_image:t('تقارب في معنى الوصفين، تدعمه مقارنة صور الغرضين.','The descriptions are similar in meaning, with additional evidence from the photos.'),
    image:t('اقتراح سابق مبني على تشابه صور الغرضين.','Earlier suggestion based on image similarity.')
  }[match.matchReason];
  if(!reason)return '';
  const facts=[];
  if(lost.categoryId!=null&&String(lost.categoryId)===String(found.categoryId)&&lost.categoryName)facts.push(t('الفئة المشتركة: ','Shared category: ')+n(lost.categoryName));
  if(lost.locationText?.trim() && lost.locationText.trim().toLowerCase()===found.locationText?.trim().toLowerCase())facts.push(t('المكان المشترك: ','Shared place: ')+lost.locationText.trim());
  return `<div class="evidence"><strong>${t('درجة التقارب','Similarity score')} <bdi>${number(match.similarityScore,1)}%</bdi></strong><p>${e(reason)} ${facts.map(e).join(' · ')}</p></div>`;
}
async function renderMatches(){
  const matches=await api('/matches/mine');
  matches.sort((a,b)=>(Number(b.similarityScore)-Number(a.similarityScore)) || (new Date(b.createdAt)-new Date(a.createdAt)));
  const rows=matches.map(m=>{
    const finder=Number(session.user.id)===Number(m.foundReport.userId),action=[];
    if(m.matchStatus==='suggested')action.push(a('/item/'+m.foundReport.id,finder?t('عرض بلاغ المعثور عليه','View found report'):t('مراجعة وطلب استرداد','Review and claim'),'reports','btn outline compact'));
    if(['contacted','confirmed','rejected'].includes(m.matchStatus))action.push(a('/messages/'+m.id,n('messages'),'message','btn outline compact'));
    if(m.matchStatus==='contacted' && finder){
      action.push(`<button class="btn primary compact" data-decision="confirm" data-id="${m.id}">${t('تأكيد التسليم','Confirm return')}</button><button class="btn quiet-danger compact" data-decision="reject" data-id="${m.id}">${t('رفض الطلب','Decline claim')}</button>`);
    }
    return `<article class="panel match-card"><div class="section-heading">${tag(m.matchStatus)}${m.matchReason?'':`<small>${t('طلب استرداد يدوي','Manual claim')}</small>`}</div>
    <div class="match-pair">${[m.lostReport,m.foundReport].map(r=>`<div><span class="meta">${n(r.reportType)}</span><h2><a dir="auto" href="/item/${r.id}">${e(r.itemName)}</a></h2><p class="excerpt" dir="auto">${e(r.description)}</p></div>`).join('')}</div>${matchEvidence(m)}<div class="actions">${action.join('')}</div></article>`;
  }).join('');
  page(n('matches'),head(n('matches'),t('اقتراحات مرتّبة حسب درجة التقارب. راجع التفاصيل للتأكد من هوية الغرض.','Suggestions are ranked by similarity. Review the details to check the item’s identity.'))+
    (rows||empty('match',t('لا توجد مطابقات حتى الآن','No matches yet'),t('ستظهر الاقتراحات هنا بعد مقارنة بلاغك بالبلاغات الأخرى.','Suggestions will appear here after your report is compared with others.'),a('/browse',n('browse'),'search','btn outline'))));
  document.querySelectorAll('[data-decision]').forEach(b=>b.onclick=async()=>{
    const confirmReturn=b.dataset.decision==='confirm';
    if(!confirm(confirmReturn?t('تأكيد استلام الغرض وإزالة صور البلاغين؟','Confirm the handover and remove photos from both reports?'):t('هل تريد رفض طلب الاسترداد؟','Decline this claim?')))return;
    const restore=busy(b);
    try{await api('/matches/'+b.dataset.id+'/'+b.dataset.decision,{method:'POST'});await renderMatches();notice(confirmReturn?t('تم تأكيد تسليم الغرض.','Return confirmed.'):t('تم رفض الطلب.','Claim declined.'));}
    catch(error){notice(error.message,true);}finally{restore();}
  });
}
async function renderSaved(){
  const ids=savedIds(), found=[];
  for(let i=0;i<ids.length;i+=12){
    const rows=await Promise.all(ids.slice(i,i+12).map(async id=>{try{return await api('/reports/'+id);}catch(error){if(error.status===404)return null;throw error;}}));
    found.push(...rows.filter(Boolean));
  }
  page(n('saved'),head(n('saved'),t('البلاغات التي حفظتها في هذا المتصفح.','Reports saved in this browser.'))+(found.length?`<div class="item-grid">${found.map(r=>card(r)).join('')}</div>`:empty('saved',t('لا توجد بلاغات محفوظة','No saved reports'),t('اضغط رمز القلب على أي بلاغ للعودة إليه هنا.','Use the heart on a report to find it here.'),a('/browse',n('browse'),'search','btn outline'))));
}
async function renderNotifications(){
  const rows=await api('/notifications');
  page(n('notifications'),head(n('notifications'),'',a('/settings',n('settings'),'settings','btn outline'))+`<section class="panel">${rows.length?rows.map(notificationRow).join(''):empty('bell',t('لا إشعارات حتى الآن','No notifications yet'),t('ستجد هنا مستجدات المطابقات والرسائل والتسليم.','Match, message and handover updates will appear here.'))}</section>`);
}
async function renderMessages(id){
  const matches=await api('/matches/mine');
  const threads=matches.filter(m=>m.matchStatus!=='suggested'||String(m.id)===String(id));
  const selected=id?threads.find(m=>String(m.id)===id):threads[0];
  const messages=selected?await api('/matches/'+selected.id+'/messages'):[];
  const list=threads.map(m=>{
    const other=Number(session.user.id)===Number(m.lostReport.userId)?m.foundReport:m.lostReport;
    return `<a class="thread-link${selected?.id===m.id?' current':''}" href="/messages/${m.id}"><strong dir="auto">${e(other.itemName)}</strong><small>${n(m.matchStatus)}</small></a>`;
  }).join('');
  const current=selected?`<section class="thread"><h2><bdi>${e(selected.lostReport.itemName)}</bdi> ↔ <bdi>${e(selected.foundReport.itemName)}</bdi></h2>
  <div id="message-list" class="message-list">${messages.map(m=>`<div class="bubble${Number(m.senderId)===Number(session.user.id)?' mine':''}"><p dir="auto">${e(m.messageBody)}</p><small>${e(m.senderName)} · ${e(new Date(m.sentAt).toLocaleString(lang))}</small></div>`).join('')||`<p class="muted">${t('لا توجد رسائل في هذه المحادثة بعد.','No messages in this conversation yet.')}</p>`}</div>
  ${['contacted','confirmed'].includes(selected.matchStatus)?`<form class="stack" id="message-form"><label>${t('رسالتك','Your message')}<textarea name="messageBody" required maxlength="4000" rows="2" dir="auto"></textarea></label>${formError}${btn(t('إرسال','Send'),'arrow')}</form>`:`<p>${selected.matchStatus==='suggested'?t('يمكن بدء المحادثة بعد إرسال طلب الاسترداد.','The conversation opens after a claim is sent.'):t('أُغلقت المحادثة.','The conversation is closed.')}</p>`}</section>`:empty('message',t('اختر محادثة','Choose a conversation'));
  page(n('messages'),head(n('messages'))+(threads.length?`<div class="message-layout"><nav>${list}</nav>${current}</div>`:empty('message',t('لا توجد محادثات بعد','No conversations yet'),t('تفتح المحادثة عند إرسال طلب استرداد بين بلاغين.','A conversation opens when a claim connects two reports.'),a('/matches',n('matches'),'match','btn outline'))));
  if($('#message-list'))$('#message-list').scrollTop=$('#message-list').scrollHeight;
  if($('#message-form'))handleForm('#message-form',async(form,data)=>{
    const messageBody=String(data.get('messageBody')).trim();
    if(!messageBody)throw new Error(t('اكتب رسالة أولًا.','Write a message first.'));
    await api('/matches/'+selected.id+'/messages',{method:'POST',body:{messageBody}});await renderMessages(String(selected.id));
  },t('جارٍ الإرسال…','Sending…'));
}

async function renderAccount(settings){
  const user=await api('/auth/me');
  mergeUser(user);shell();
  const title=n(settings?'settings':'profile');
  const photoForm=`<section class="panel"><h2>${t('الصورة الشخصية','Profile photo')}</h2><form id="avatar-form" class="stack"><div class="profile-id">${avatar(user,'large')}<div><strong dir="auto">${e(user.fullName)}</strong><small dir="ltr">${e(user.email)}</small></div></div>
  <label>${t('اختر صورة جديدة','Choose a new photo')}<input type="file" name="image" required accept="image/jpeg,image/png,image/webp"><small>${t('JPG أو PNG أو WEBP، حتى ٥ ميغابايت.','JPG, PNG or WEBP, up to 5 MB.')}</small></label>${formError}${btn(t('رفع الصورة','Upload photo'),'upload','btn outline')}</form></section>`;
  const check=(key,label,description)=>`<label class="setting"><span><strong>${label}</strong><small>${description}</small></span><input type="checkbox" name="${key}"${user[key]?' checked':''}></label>`;
  const preferences=`<section class="panel"><h2>${t('تفضيلات الحساب','Account preferences')}</h2><form class="stack" id="prefs-form"><label>${n('language')}<select name="language"><option value="ar"${lang==='ar'?' selected':''}>العربية</option><option value="en"${lang==='en'?' selected':''}>English</option></select></label>
  ${check('notifyMatches',t('إشعارات المطابقات','Match notifications'),t('إشعار داخل الموقع عند ظهور اقتراح مطابقة.','An in-app notification when a possible match appears.'))}
  ${check('notifyUpdates',t('تحديثات البلاغات','Report updates'),t('إشعارات داخل الموقع بشأن طلبات الاسترداد وتسليم الأغراض.','In-app updates about claims and handovers.'))}
  ${check('allowLocation',t('مشاركة الموقع في البلاغات','Location sharing for reports'),t('يتيح زرّ الموقع في البلاغ طلب إذن المتصفح. تُنشر الإحداثيات مع البلاغ الذي تختار مشاركتها فيه.','Let the report form request browser permission when you choose. Coordinates are published with the individual report you attach them to.'))}
  ${formError}${btn(n('save'),'check')}</form></section>`;
  const password=`<section class="panel"><h2>${t('تغيير كلمة المرور','Change password')}</h2><form class="stack" id="password-form"><label>${t('كلمة المرور الحالية','Current password')}<input name="currentPassword" type="password" required autocomplete="current-password"></label><label>${t('كلمة المرور الجديدة','New password')}<input name="newPassword" type="password" required minlength="8" autocomplete="new-password"><small>${t('ثمانية أحرف على الأقل.','At least eight characters.')}</small></label>${formError}${btn(t('تغيير كلمة المرور','Change password'),'shield','btn outline')}</form></section>`;
  const profile=`<section class="panel"><div class="profile-id">${avatar(user,'large')}<div><h2 dir="auto">${e(user.fullName)}</h2><small dir="ltr">${e(user.email)}</small></div></div><form class="stack" id="profile-form"><label>${t('الاسم الكامل','Full name')}<input name="fullName" required minlength="2" maxlength="150" autocomplete="name" value="${e(user.fullName)}"></label><label>${t('رقم الهاتف (اختياري)','Phone number (optional)')}<input name="phone" type="tel" maxlength="30" autocomplete="tel" dir="ltr" value="${e(user.phone)}"></label>${formError}${btn(n('save'),'check')}</form></section>`;
  const end=`<section class="panel"><button class="btn quiet-danger" data-logout>${icon('logout')}${n('logout')}</button></section>`;
  page(title,head(title,'',a(settings?'/profile':'/settings',n(settings?'profile':'settings'),settings?'user':'settings','btn outline'))+`<div class="stack account-panels">${settings?photoForm+preferences+password+end:profile}</div>`,'narrow');
  if(!settings){
    handleForm('#profile-form',async(form,data)=>{mergeUser(await changeProfile(Object.fromEntries(data)));await renderAccount(false);notice(t('حُفظ ملفك الشخصي.','Profile saved.'));});return;
  }
  handleForm('#avatar-form',async(form,data)=>{
    const image=data.get('image');
    if(image.size>5*1024*1024||!/\.(?:jpe?g|png|webp)$/i.test(image.name))throw new Error(t('اختر صورة JPG أو PNG أو WEBP لا تتجاوز ٥ ميغابايت.','Choose a JPG, PNG or WEBP image up to 5 MB.'));
    const result=await api('/auth/avatar',{method:'POST',body:data});
    mergeUser({avatarUrl:result.avatarUrl});await renderAccount(true);notice(t('تغيّرت صورتك الشخصية.','Profile photo updated.'));
  },t('جارٍ رفع الصورة…','Uploading photo…'));
  handleForm('#prefs-form',async(form,data)=>{
    mergeUser(await changeProfile({language:data.get('language'),notifyMatches:data.has('notifyMatches'),notifyUpdates:data.has('notifyUpdates'),allowLocation:data.has('allowLocation')}));
    await renderAccount(true);notice(t('حُفظت تفضيلاتك.','Preferences saved.'));
  });
  handleForm('#password-form',async(form,data)=>{mergeUser(await changeProfile(Object.fromEntries(data)));form.reset();notice(t('تغيّرت كلمة المرور.','Password changed.'));});
}
function chart(points) {
  const width=780,height=200,pad=28,max=Math.max(1,...points.map(p=>Math.max(p.lost,p.found)));
  const x=i=>pad+i*(width-2*pad)/Math.max(1,points.length-1);
  const y=v=>height-pad-(height-2*pad)*v/max;
  const ticks=[...new Set([0,Math.round(max/2),max])];
  return `<svg viewBox="0 0 ${width} ${height+10}" class="chart" role="img" aria-label="${t('عدد بلاغات المفقودات والمعثورات حسب اليوم','Lost and found reports by day')}" direction="ltr">
  ${ticks.map(tick=>`<path d="M${pad} ${y(tick)}H${width-pad}" class="gridline"/><text x="${pad-5}" y="${y(tick)+4}" text-anchor="end">${number(tick)}</text>`).join('')}
  ${['lost','found'].map(key=>`<polyline class="line ${key}" points="${points.map((p,i)=>x(i)+','+y(p[key])).join(' ')}"/>${points.map((p,i)=>`<circle class="dot ${key}" cx="${x(i)}" cy="${y(p[key])}" r="2.5"><title>${e(date(p.date))} · ${n(key)} · ${number(p[key])}</title></circle>`).join('')}`).join('')}
  ${[0,Math.floor(points.length/2),points.length-1].filter(i=>points[i]).map(i=>`<text x="${x(i)}" y="${height+3}" text-anchor="middle">${e(new Date(points[i].date+'T12:00:00').toLocaleDateString(lang,{month:'short',day:'numeric'}))}</text>`).join('')}</svg>`;
}
async function renderAdmin(path){
  const overview=path==='/admin',analytics=path==='/admin/analytics',manage=path==='/admin/items',usersPage=path==='/admin/users';
  const title=n(overview?'admin':analytics?'analytics':manage?'adminItems':usersPage?'users':'adminReports');
  const [stats,reports,users]=await Promise.all([overview||analytics||usersPage?api('/admin/stats'):null,overview||manage||path==='/admin/reports'?api('/admin/reports'):[],usersPage?api('/admin/users'):[]]);
  if(!session.user.isAdmin){mergeUser({isAdmin:true});shell();}
  const statsBlock=overview||analytics?metrics([['reports',stats.totalReports,t('إجمالي البلاغات','Total reports'),'/admin/reports'],['box',stats.resolved,t('تم التسليم','Resolved')],['clock',stats.pending,t('قيد المراجعة','Pending')]]):'';
  const chartBlock=overview||analytics?`<section class="panel chart-panel"><div class="section-heading"><h2>${t('البلاغات عبر الوقت','Reports over time')}</h2><select aria-label="${t('المدة','Date range')}" id="range">${[30,14,7].map(days=>`<option value="${days}">${t(`آخر ${number(days)} أيام`,`Last ${days} days`)}</option>`).join('')}</select></div><p class="legend"><span>${n('lost')}</span><span>${n('found')}</span></p><div id="chart">${chart(stats.reportsOverTime)}</div></section>`:'';
  const reportsBlock=overview||manage||path==='/admin/reports'?`<section class="panel"><div class="section-heading"><h2>${overview?t('أحدث البلاغات','Recent reports'):title}</h2>${overview?a('/admin/reports',t('عرض الكل','View all'),'arrow','text-link'):''}</div>${(overview?reports.slice(0,5):reports).map(r=>reportRow(r,manage&&!['closed','returned'].includes(r.status)?`<button class="btn outline compact" data-admin-close="${r.id}">${t('إغلاق البلاغ','Close report')}</button>`:'')).join('')||empty('reports',t('لا توجد بلاغات','No reports'))}</section>`:'';
  const userBlock=usersPage?`<section class="panel"><h2>${t('الحسابات النشطة','Active accounts')} · ${number(stats.activeUsers)}</h2>${users.map(u=>`<div class="list-row">${avatar(u)}<div class="list-info"><strong dir="auto">${e(u.fullName)}</strong><small><bdi>${e(u.email)}</bdi></small></div>${tag(u.accountStatus)}<button class="btn outline compact" data-user="${u.id}" data-status="${u.accountStatus==='active'?'disabled':'active'}">${u.accountStatus==='active'?t('تعطيل','Disable'):t('تفعيل','Enable')}</button></div>`).join('')}</section>`:'';
  page(title,head(title)+`<nav class="tabs admin-tabs">${links.filter(row=>row[2].startsWith('/admin')).map(([k,g,url])=>`<a href="${url}"${url===path?' class="current" aria-current="page"':''}>${n(k)}</a>`).join('')}</nav>`+statsBlock+chartBlock+reportsBlock+userBlock);
  if($('#range'))$('#range').onchange=ev=>$('#chart').innerHTML=chart(stats.reportsOverTime.slice(-Number(ev.target.value)));
  document.querySelectorAll('[data-admin-close],[data-user]').forEach(b=>b.onclick=async()=>{
    const close=Boolean(b.dataset.adminClose);
    if(close&&!confirm(t('إغلاق البلاغ وإزالة صوره؟','Close the report and remove its photos?')))return;
    const restore=busy(b);
    try{await api(close?'/admin/reports/'+b.dataset.adminClose:'/admin/users/'+b.dataset.user,{method:'PATCH',body:close?{status:'closed'}:{accountStatus:b.dataset.status}});await renderAdmin(path);notice(t('تم حفظ التغيير.','Change saved.'));}
    catch(error){notice(error.message,true);}finally{restore();}
  });
}
// Render authenticated account, match, messaging, and administration workflows.
