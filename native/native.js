/* Phần riêng của app Android: đọc bằng giọng của máy (TTS Android), đọc tiếp khi tắt màn hình, tự cập nhật từ GitHub.
   File này được chèn vào trang lúc đóng gói app, không dùng khi mở trang trên trình duyệt. */
(function(){
  const C=window.Capacitor;
  if(!C||!C.isNativePlatform||!C.isNativePlatform())return;
  const PL=C.Plugins||{};
  const TTS=PL.TextToSpeech,HTTP=PL.CapacitorHttp,APP=PL.App,BROWSER=PL.Browser,DT=PL.DocTruyen;
  const INFO=window.__DT_BUILD||{web:'0',native:0,sources:[]};

  /* ---------- 1. speechSynthesis chạy bằng TTS của Android (WebView không có sẵn) ---------- */
  if(TTS){
    let voices=[],seq=0,cur=null;
    const synth={
      speaking:false,pending:false,paused:false,onvoiceschanged:null,
      getVoices(){return voices},
      speak(u){
        const id=++seq;cur=u;synth.speaking=true;
        const vi=u.voice&&typeof u.voice.__i==='number'?u.voice.__i:-1;
        const opt={text:String(u.text||''),lang:u.lang||'vi-VN',rate:u.rate||1,pitch:u.pitch||1,volume:u.volume==null?1:u.volume,queueStrategy:0};
        if(vi>=0)opt.voice=vi;
        setTimeout(()=>{try{u.onstart&&u.onstart({utterance:u})}catch(e){}},0);
        TTS.speak(opt).then(()=>{if(id!==seq)return;synth.speaking=false;cur=null;try{u.onend&&u.onend({utterance:u})}catch(e){}},
          err=>{if(id!==seq)return;synth.speaking=false;cur=null;try{u.onerror&&u.onerror({utterance:u,error:'synthesis-failed',message:String(err&&err.message||err)})}catch(e){}});
      },
      cancel(){seq++;synth.speaking=false;synth.pending=false;cur=null;TTS.stop().catch(()=>{})},
      pause(){synth.cancel()},resume(){},
      addEventListener(t,f){if(t==='voiceschanged')synth.onvoiceschanged=f},removeEventListener(){}
    };
    function Utter(text){this.text=text||'';this.lang='vi-VN';this.rate=1;this.pitch=1;this.volume=1;this.voice=null;this.onend=this.onerror=this.onstart=null}
    try{Object.defineProperty(window,'speechSynthesis',{value:synth,configurable:true,writable:true})}catch(e){window.speechSynthesis=synth}
    window.SpeechSynthesisUtterance=Utter;
    const load=()=>TTS.getSupportedVoices().then(r=>{
      voices=(r.voices||[]).map((v,i)=>({voiceURI:v.voiceURI,name:v.name,lang:(v.lang||'').replace('_','-'),localService:v.localService,default:v.default,__i:i}));
      if(typeof synth.onvoiceschanged==='function')try{synth.onvoiceschanged()}catch(e){}
    }).catch(()=>{});
    load();setTimeout(load,1500);setTimeout(load,5000);
  }

  /* ---------- 1b. chỗ đang đọc: ghi thêm một bản xuống bộ nhớ của app (ghi ngay, không chờ), trang mở đầu nạp lại khi mở app ---------- */
  const KV=new Set(['dt_pos','dt_last','dt_prefs']);
  if(DT&&typeof DT.saveKv==='function'){
    const set=Storage.prototype.setItem,del=Storage.prototype.removeItem;
    Storage.prototype.setItem=function(k,v){set.call(this,k,v);if(this===window.localStorage&&KV.has(k))DT.saveKv({key:k,value:String(v)}).catch(()=>{})};
    Storage.prototype.removeItem=function(k){del.call(this,k);if(this===window.localStorage&&KV.has(k))DT.saveKv({key:k}).catch(()=>{})};
  }

  /* ---------- 2. đọc tiếp khi tắt màn hình: dịch vụ chạy nền khi đang nghe ---------- */
  let fg=false,callPaused=false;
  function playingNow(){const p=document.getElementById('icoPause');return !!(p&&!p.hidden)}
  const playBtn=()=>{const b=document.getElementById('play');b&&b.click()};
  /* bảng điều khiển trên màn hình khoá: giữ cả lúc tạm dừng (để bấm đọc tiếp), tắt khi rời trang đọc hoặc dừng quá 15 phút */
  const q=id=>document.getElementById(id);
  let pausedAt=0,lastSent='';
  setInterval(()=>{
    if(!DT)return;
    const on=playingNow();if(on)callPaused=false;
    const rd=q('reader'),inReader=!!(rd&&!rd.hidden);
    if(on)pausedAt=0;else if(fg&&!pausedAt)pausedAt=Date.now();
    const keep=on||callPaused||(fg&&inReader&&pausedAt&&Date.now()-pausedAt<15*60*1000);
    const t=q('rtitle'),title=(t&&t.textContent)||'Đọc và nghe truyện';
    if(keep&&!fg){fg=true;lastSent='';DT.start({title}).catch(()=>{})}
    else if(!keep&&fg){fg=false;pausedAt=0;DT.stop().catch(()=>{});return}
    if(!fg||typeof DT.media!=='function')return;
    const h=document.querySelector('#text h2'),sk=q('seek');
    const st={title,chapter:(h&&h.textContent)||'',playing:on,pos:sk?Number(sk.value)||0:0,dur:sk?(Number(sk.max)||0)+1:0};
    const k=JSON.stringify(st);if(k===lastSent)return;lastSent=k;
    DT.media(st).catch(()=>{});
  },1000);
  const click=id=>{const b=q(id);b&&b.click()};
  if(DT&&DT.addListener){
    DT.addListener('stopPressed',()=>{callPaused=false;if(playingNow())playBtn()});
    /* nút trên màn hình khoá, thông báo, tai nghe */
    DT.addListener('media',e=>{
      const a=e&&e.a;callPaused=false;lastSent='';
      if(a==='play'){if(!playingNow())playBtn()}
      else if(a==='pause'){if(playingNow())playBtn()}
      else if(a==='next')click('nextS');
      else if(a==='prev')click('prevS');
      else if(a==='nextCh')click('nextCh');
      else if(a==='prevCh')click('prevCh');
      else if(a==='seek'){const sk=q('seek');if(sk){sk.value=String(Math.max(0,Math.min(Number(sk.max)||0,Number(e.v)||0)));sk.dispatchEvent(new Event('change'))}}
    });
    /* ---------- 2b. có cuộc gọi: tạm dừng; gọi xong: đọc tiếp ---------- */
    DT.addListener('call',e=>{
      if(e&&e.on){if(playingNow()){callPaused=true;playBtn()}}
      else if(callPaused){setTimeout(()=>{if(callPaused&&!playingNow()){callPaused=false;playBtn()}},1200)}
    });
  }

  /* ---------- 3. cập nhật từ GitHub ---------- */
  const LSK='dt_upd',TOKK='dt_gh_token';
  const cmp=(a,b)=>{a=String(a).split('.').map(Number);b=String(b).split('.').map(Number);for(let i=0;i<Math.max(a.length,b.length);i++){const d=(a[i]||0)-(b[i]||0);if(d)return d>0?1:-1}return 0};
  const curWeb=()=>window.__DT_WEB||INFO.web;
  let native=INFO.native,state={msg:'',apk:null,ready:null};
  async function nativeCode(){try{const i=await APP.getInfo();native=Number(i.build)||native}catch(e){}return native}
  async function get(url,headers,type){
    if(HTTP){const r=await HTTP.request({url,method:'GET',headers:headers||{},responseType:type||'text',connectTimeout:15000,readTimeout:60000});
      if(r.status<200||r.status>=300)throw new Error('HTTP '+r.status);return r.data}
    const r=await fetch(url,{headers:headers||{},cache:'no-store'});if(!r.ok)throw new Error('HTTP '+r.status);return type==='json'?r.json():r.text();
  }
  /* tìm thông tin bản mới: thử lần lượt các nguồn công khai; có mã truy cập thì đọc thẳng kho riêng tư */
  async function manifest(){
    const errs=[];const tok=localStorage.getItem(TOKK);
    if(tok&&INFO.repo){
      try{
        const h={Authorization:'Bearer '+tok,Accept:'application/vnd.github.raw+json','X-GitHub-Api-Version':'2022-11-28'};
        const file=n=>get('https://api.github.com/repos/'+INFO.repo+'/contents/'+n+'?ref='+(INFO.branch||'ban-moi')+'&t='+Date.now(),h,'text');
        const t=await file('update.json');const m=typeof t==='string'?JSON.parse(t):t;
        m.getHtml=()=>file('app.html');m.apk=m.apkPage||null;return m;
      }catch(e){errs.push('kho riêng tư: '+e.message)}
    }
    for(const src of INFO.sources||[]){
      try{const t=await get(src+(src.includes('?')?'&':'?')+'t='+Date.now(),{},'text');const m=typeof t==='string'?JSON.parse(t):t;
        const base=src.replace(/[^/]*$/,'');m.getHtml=()=>get(new URL(m.html||'app.html',base).href,{},'text');
        m.apk=m.apk?new URL(m.apk,base).href:(m.apkPage||null);return m}
      catch(e){errs.push(e.message)}
    }
    throw new Error(errs.length?'chưa đọc được nơi để bản mới ('+errs[errs.length-1]+')':'chưa có nơi để bản mới');
  }
  async function check(manual){
    setMsg('Đang kiểm tra bản mới…');
    try{
      const m=await manifest();await nativeCode();
      if(Number(m.native)>native){
        state.apk=m.apk;
        setMsg('Có bản app mới '+m.web+' cần cài lại file APK một lần (phần lõi của app thay đổi).');banner('Có bản app mới cần cài file APK.','Tải APK',openApk);return;
      }
      if(cmp(m.web,curWeb())<=0){setMsg('Bạn đang dùng bản mới nhất ('+curWeb()+').');if(manual)toast2('Đang dùng bản mới nhất');return}
      setMsg('Đang tải bản '+m.web+'…');
      const html=await m.getHtml();
      if(typeof html!=='string'||html.length<5000||!/id="play"/.test(html))throw new Error('file bản mới không đúng');
      localStorage.setItem(LSK,JSON.stringify({web:m.web,native:Number(m.native)||0,html,at:Date.now()}));
      state.ready=m.web;setMsg('Đã tải bản '+m.web+'. Mở lại app để dùng bản mới.');
      banner('Đã có bản mới '+m.web+'.','Dùng ngay',()=>location.reload());
    }catch(e){setMsg('Chưa kiểm tra được bản mới: '+e.message);if(manual)toast2('Chưa kiểm tra được bản mới')}
  }
  function openApk(){if(!state.apk)return;if(BROWSER)BROWSER.open({url:state.apk}).catch(()=>window.open(state.apk,'_system'));else window.open(state.apk,'_system')}

  /* ---------- giao diện nhỏ: dòng Phiên bản trong Tuỳ chỉnh và thanh báo bản mới ---------- */
  function el(h){const d=document.createElement('div');d.innerHTML=h.trim();return d.firstChild}
  function toast2(m){const t=document.getElementById('toast');if(!t)return;t.textContent=m;t.hidden=false;clearTimeout(toast2.h);toast2.h=setTimeout(()=>t.hidden=true,2600)}
  function setMsg(m){state.msg=m;const p=document.getElementById('updMsg');if(p)p.textContent=m}
  function banner(text,btn,fn){
    let b=document.getElementById('updBar');
    if(!b){b=el('<div id="updBar" style="position:fixed;left:12px;right:12px;bottom:calc(14px + env(safe-area-inset-bottom));z-index:99;display:flex;gap:10px;align-items:center;padding:12px 14px;border-radius:14px;background:#14324a;color:#fff;font:500 14px/1.35 \'Be Vietnam Pro\',system-ui,sans-serif;box-shadow:0 8px 24px rgba(0,0,0,.3)"><span style="flex:1"></span><button style="border:0;border-radius:10px;padding:8px 12px;background:#f2b84b;color:#14324a;font:600 14px \'Be Vietnam Pro\',system-ui,sans-serif"></button><button aria-label="Đóng" style="border:0;background:none;color:#fff;font-size:20px;padding:0 4px">×</button></div>');document.body.appendChild(b)}
    b.children[0].textContent=text;b.children[1].textContent=btn;b.children[1].onclick=fn;b.children[2].onclick=()=>b.remove();
  }
  function addRow(){
    const sheet=document.querySelector('#setSheet > div');if(!sheet||document.getElementById('updRow'))return;
    const r=el('<div class="row" id="updRow"><span class="lb">Phiên bản <span class="val" id="updVer"></span></span>'+
      '<div class="seg"><button class="chip" id="updCheck">Kiểm tra bản mới</button><button class="chip" id="updTok">Mã GitHub</button></div>'+
      '<p class="hint" id="updMsg"></p></div>');
    sheet.appendChild(r);
    document.getElementById('updVer').textContent=curWeb();
    document.getElementById('updMsg').textContent=state.msg;
    document.getElementById('updCheck').onclick=()=>state.apk?openApk():state.ready?location.reload():check(true);
    document.getElementById('updTok').onclick=()=>{
      const v=prompt('Chỉ cần khi kho trên GitHub để riêng tư. Dán mã truy cập chỉ đọc (fine-grained token, quyền Contents: Read-only). Để trống rồi bấm OK để xoá mã.',localStorage.getItem(TOKK)?'(đã lưu)':'');
      if(v===null||v==='(đã lưu)')return;if(v.trim())localStorage.setItem(TOKK,v.trim());else localStorage.removeItem(TOKK);check(true)};
  }
  function ready(){
    addRow();
    setTimeout(()=>{const v=document.getElementById('vbox');if(v&&v.innerHTML.trim())try{const b=JSON.parse(localStorage.getItem('dt_boot')||'null');if(b){b.n=0;localStorage.setItem('dt_boot',JSON.stringify(b))}}catch(e){}},2500);
    setTimeout(()=>check(false),3000);
    if(APP&&APP.addListener)APP.addListener('resume',()=>{if(!state.ready&&!state.apk&&Date.now()-(ready.last||0)>3600e3){ready.last=Date.now();check(false)}});
    ready.last=Date.now();
  }
  /* trang được viết lại bằng document.write nên có thể đã qua DOMContentLoaded: chờ đến khi thấy nút Nghe */
  (function wait(n){if(document.getElementById('setSheet')&&document.getElementById('play'))setTimeout(ready,1500);else if(n<200)setTimeout(()=>wait(n+1),50)})(0);
  window.DocTruyenApp={check,version:()=>curWeb()};
})();
