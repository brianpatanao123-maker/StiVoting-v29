// The 3D building on the admin sign-in page (from the "LoVote Admin Login" design).
window.LoginBuilding = (function(){
  /* palette: clay-style faces (top / +y front / +x right) */
  var WH={t:'#f8fbff',f:'#e4ecf6',r:'#c8d6e8'},BL={t:'#4a95ee',f:'#2072d4',r:'#1858a8'},
      YE={t:'#fff25a',f:'#f4d51c',r:'#d0af10'},GR={t:'#dfe6ef',f:'#c3cedd',r:'#a6b4c8'},
      BS={t:'#d3ebfb',f:'#a9d1ee',r:'#8bbcdf'};
  var scene=document.getElementById('scene');
  function el(c,s,h){var d=document.createElement('div');if(c)d.className=c;d.style.cssText=s||'';if(h)d.innerHTML=h;return d}
  function box(o){
    var c=o.c,b=el('b','left:'+o.x+'px;top:'+o.y+'px;width:'+o.w+'px;height:'+o.d+'px;transform:translateZ('+o.z+'px)');
    if(!o.noTop)b.appendChild(el('','left:0;top:0;width:'+o.w+'px;height:'+o.d+'px;background:'+c.t+';transform:translateZ('+o.h+'px);'+(o.rad?'border-radius:'+o.rad+'px':'')));
    b.appendChild(el('','left:0;top:'+(o.d-o.h)+'px;width:'+o.w+'px;height:'+o.h+'px;background:'+(o.fbg||c.f)+';transform-origin:0 100%;transform:rotateX(-90deg)',o.fh));
    if(!o.noRight)b.appendChild(el('','left:'+o.w+'px;top:'+(o.d-o.h)+'px;width:'+o.d+'px;height:'+o.h+'px;background:'+(o.rbg||c.r)+';transform-origin:0 100%;transform:rotateZ(-90deg) rotateX(-90deg)',o.rh));
    b.appendChild(el('','left:0;top:'+(-o.h)+'px;width:'+o.w+'px;height:'+o.h+'px;background:'+(o.fbg||c.r)+';transform-origin:0 100%;transform:rotateX(-90deg)',o.fh));
    if(!o.noRight)b.appendChild(el('','left:0;top:'+(o.d-o.h)+'px;width:'+o.d+'px;height:'+o.h+'px;background:'+(o.rbg||c.f)+';transform-origin:0 100%;transform:rotateZ(-90deg) rotateX(-90deg)',o.rh));
    scene.appendChild(b);return b}
  function wn(l,t,w,h,cls,extra){return '<div class="w '+(cls||'')+'" style="left:'+l+'px;top:'+t+'px;width:'+w+'px;height:'+h+'px;'+(extra||'')+'"></div>'}
  var Z=27,G=52,FL=37;
  var GY={t:'#c4cdd9',f:'#97a3b5',r:'#7c899e'},
      GL='background:linear-gradient(100deg,#163a6e 0%,#24569a 38%,#3f78bf 46%,#1b4479 58%,#0f2b55 100%)',
      LV='background:repeating-linear-gradient(180deg,#eef3f9 0 5px,#b9c6d6 5px 7px)';
  /* plinth + pavement */
  box({x:0,y:0,z:0,w:400,d:400,h:Z,c:BS});
  box({x:16,y:16,z:Z,w:368,d:368,h:3,c:{t:'#e7f5fe',f:'#c3e2f6',r:'#a6cfe9'}});
  /* yellow-and-black curb along the driveway */
  box({x:20,y:384,z:Z+3,w:300,d:6,h:4,c:{t:'repeating-linear-gradient(90deg,#f4d51c 0 14px,#1d2433 14px 28px)',f:'#d0af10',r:'#1d2433'},
    fbg:'repeating-linear-gradient(90deg,#d9b812 0 14px,#141a26 14px 28px)'});
  /* ground floor: louvred panels, glass lobby */
  box({x:46,y:70,z:Z,w:292,d:222,h:G,c:WH,
    fh:wn(10,10,70,38,'',LV+';border-radius:2px')+wn(90,8,30,44,'',GL)+wn(130,4,96,48,'',GL+';border-radius:2px 2px 0 0')+wn(236,10,46,38,'',LV+';border-radius:2px'),
    rh:wn(14,10,60,36,'',GL+';border-radius:2px')+wn(86,10,60,36,'',LV)+wn(158,10,50,36,'',GL+';border-radius:2px')});
  /* left wing: grey, with dark window bands and blue sun-shade ledges */
  var wf='';for(var i=0;i<4;i++)wf+=wn(10,10+i*FL,84,20,'',GL+';border-radius:2px');
  box({x:46,y:90,z:Z+G,w:104,d:180,h:FL*4+4,c:GY,fh:wf});
  for(i=0;i<4;i++)box({x:38,y:262,z:Z+G+i*FL+FL-6,w:114,d:24,h:5,c:BL});
  box({x:42,y:86,z:Z+G+FL*4+4,w:112,d:188,h:6,c:GY});
  /* central tower: white piers, tall glass strips, blue + yellow pin-stripes */
  var TZ=Z+G,TH=200,tf='';
  tf+=wn(10,0,106,34,'','background:'+GY.f);
  [16,48,80].forEach(function(l){tf+=wn(l,44,24,TH-52,'',GL+';border-radius:2px')});
  tf+=wn(42,44,3,TH-52,'','background:'+YE.f)+wn(74,44,3,TH-52,'','background:'+BL.f);
  box({x:150,y:80,z:TZ,w:126,d:192,h:TH,c:WH,fh:tf,
    rh:wn(20,10,150,22,'','background:'+GY.f)});
  /* projecting fins framing the tower, rising past the roof */
  var fin='linear-gradient(90deg,#f4f8fd 0 55%,#2072d4 55% 75%,#f4f8fd 75%)';
  box({x:144,y:76,z:TZ,w:12,d:206,h:TH+16,c:WH,fbg:fin});
  box({x:270,y:76,z:TZ,w:12,d:206,h:TH+16,c:WH,fbg:'linear-gradient(90deg,#f4f8fd 0 25%,#f4d51c 25% 45%,#f4f8fd 45%)'});
  box({x:156,y:76,z:TZ+TH,w:114,d:8,h:16,c:WH});
  /* right wing: balconies on the side */
  var RH=FL*4+12,rf='',rr='';
  for(i=0;i<4;i++){
    rf+=wn(10,8+i*FL,38,22,'',GL+';border-radius:2px');
    for(var j=0;j<3;j++)rr+=wn(12+j*54,8+i*FL,42,24,'',GL+';border-radius:2px')+wn(10+j*54,24+i*FL,46,8,'','background:repeating-linear-gradient(90deg,#f4f8fd 0 2px,transparent 2px 6px);border-top:2px solid #f4f8fd');
  }
  box({x:282,y:96,z:Z+G,w:56,d:170,h:RH,c:WH,fh:rf,rh:rr});
  box({x:280,y:94,z:Z+G+RH,w:60,d:174,h:5,c:GY});
  /* rooftop: plant box + antenna poles */
  box({x:176,y:110,z:TZ+TH,w:30,d:30,h:14,c:BS});
  [[300,110],[316,140],[330,170]].forEach(function(q){box({x:q[0],y:q[1],z:Z+G+RH+5,w:3,d:3,h:34,c:GR})});
  /* big entrance canopy with blue edge + columns */
  box({x:34,y:276,z:Z+G,w:312,d:74,h:14,c:WH,fbg:'linear-gradient(180deg,#f8fbff 0 70%,#2072d4 70%)'});
  [48,186,322].forEach(function(x){box({x:x,y:334,z:Z,w:11,d:11,h:G,c:WH})});
  /* blue gate, posts and a guard post */
  box({x:40,y:364,z:Z+3,w:236,d:4,h:30,c:BL,noTop:true,noRight:true,fbg:'repeating-linear-gradient(90deg,#2072d4 0 4px,transparent 4px 11px)'});
  box({x:40,y:364,z:Z+31,w:236,d:4,h:3,c:BL});
  [34,150,272].forEach(function(x){box({x:x,y:360,z:Z+3,w:10,d:10,h:36,c:WH})});
  box({x:294,y:352,z:Z+3,w:26,d:22,h:38,c:WH,fh:wn(7,10,12,8,'','background:'+YE.f+';border-radius:2px'),rh:wn(4,8,14,16,'',GL)});

  /* gentle sway + pointer parallax */
  var kt=-1e9,sp0=-1e9,pv=document.getElementById('pivot'),st=pv.parentNode,t0=performance.now();
  var calm=matchMedia('(prefers-reduced-motion:reduce)').matches;
  function size(){pv.style.setProperty('--s',(st.clientWidth/430).toFixed(3))}
  addEventListener('resize',size);size();
  function spin(){if(calm||performance.now()-sp0<1500)return;sp0=performance.now()}
  st.addEventListener('click',spin);
  st.addEventListener('keydown',function(e){if(e.key==='Enter'||e.key===' '){e.preventDefault();spin()}});
  function frame(now){
    var t=(now-t0)/1000,k=(now-kt)/900,q=(now-sp0)/1400,
        e=q<1?(q<.5?4*q*q*q:1-Math.pow(-2*q+2,3)/2):0,
        hop=k<1&&!calm?-Math.sin(k*Math.PI*2)*(1-k)*46:0,
        yaw=9+(calm?0:Math.sin(t*.6)*6)+(k<1&&!calm?Math.sin(k*Math.PI)*20:0)+360*e,
        bob=(calm?0:Math.sin(t*1.1)*4)+hop;
    pv.style.setProperty('--yaw',yaw.toFixed(2)+'deg');
    pv.style.marginTop=bob+'px';
    requestAnimationFrame(frame)}
  requestAnimationFrame(frame);

  // hop: the building jumps and rings spread from it; spin: it turns once around.
  function hop(){if(calm)return;kt=performance.now();st.querySelectorAll('.ring').forEach(function(g){g.classList.remove('go');void g.offsetWidth;g.classList.add('go')})}
  return {hop:hop,spin:spin,size:size};
})();
