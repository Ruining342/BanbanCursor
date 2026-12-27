const studio=$('studio'), tabs=Array.from(studio.querySelectorAll('[role=tab]'));
const hints=[
 ['一张正脸照，生成圆形头像','推荐 1024 × 1024，面部居中，无遮挡。可移动取景。保留照片外观，可跟随指针移动并显示特效。','JPG / PNG · 宽高各 256–4096 px · ≤16 MB'],
 ['一张透明全身图，保留人物轮廓','推荐 1024 × 1536，完整头发、手脚与鞋底。单图跟随并有点击特效；想展示不同动作，可在下方逐格补图。','透明 PNG · 宽高各 256–4096 px · ≤16 MB'],
 ['完整动画，适合精细制作','上传已绘好的 8 列 × 6 行透明图集，共 48 格。严格按示例顺序排列，不留格间距，不要底色、文字或网格线。','透明 PNG · 2048 × 1536 px · ≤16 MB']
];
const extraNames=['迈左脚','迈右脚','奔跑','点按','跳跃','坐下','睡觉','招手'];
const extraIDs=[[0,8,20,36,44],[2,10,21,38,46],[4,5,6,7,11,22,40,41,42,43],[16,17,18],[19,35],[25,26,27,32,33],[28,29,30,31],[14,15,34]];
const slotModes=[3,3,16,6,13,19,10,0];
let mode=0,photo=null,baseTile=null,extras=[],draft=null,saved=null,editId=0,slot=-1,busy=false,roleState='builtin',savedKind='atlas',timerToast;
const builtIn=sheet;
const canvasOf=(w,h=w)=>{let c=document.createElement('canvas');c.width=w;c.height=h;return c};
const blobOf=c=>new Promise((ok,fail)=>c.toBlob(b=>b?ok(b):fail(Error('无法导出图片，请重试。')),'image/png'));
function announce(msg){clearTimeout(timerToast);$('assist').textContent=msg;$('assist').hidden=false;timerToast=setTimeout(()=>$('assist').hidden=true,3800)}
function message(msg,err=false){$('edmsg').textContent=msg;$('edmsg').classList.toggle('bad',err)}
function roleDB(action,payload){
 return new Promise((ok,fail)=>{
  let o=indexedDB.open('feiling-local-v4',1);
  o.onupgradeneeded=()=>o.result.createObjectStore('roles');
  o.onerror=()=>fail(o.error);o.onblocked=()=>fail(Error('blocked'));
  o.onsuccess=()=>{const db=o.result,tx=db.transaction('roles',action==='get'?'readonly':'readwrite'),st=tx.objectStore('roles');
   let req=action==='get'?st.get('slot'):action==='delete'?st.delete('slot'):st.put(payload,'slot');
   tx.oncomplete=()=>{db.close();ok(req.result)};tx.onabort=()=>{db.close();fail(tx.error)};
  }
 })
}
function download(blob,name){const a=document.createElement('a');a.href=URL.createObjectURL(blob);a.download=name;document.body.append(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(a.href),30000)}
function validate(c,multi){
 const w=c.width,h=c.height,d=c.getContext('2d',{willReadFrequently:true}).getImageData(0,0,w,h).data;
 let count=new Uint32Array(48),clear=new Uint32Array(48),minX=w,minY=h,maxX=-1,maxY=-1;
 for(let y=0,j=3;y<h;y++)for(let x=0;x<w;x++,j+=4){
  let i=multi?((y>>8)*8+(x>>8)):0;
  if(d[j]<28)clear[i]++;
  else if(d[j]>64){count[i]++;if(x<minX)minX=x;if(x>maxX)maxX=x;if(y<minY)minY=y;if(y>maxY)maxY=y}
 }
 for(let i=0;i<(multi?48:1);i++){
  let id=multi?'第 '+(1+(i>>3))+' 行第 '+(1+i%8)+' 列':'立绘';
  if(count[i]<180)throw Error(id+'缺少可见人物，请换图。');
  if(clear[i]<(multi?65536:w*h)/20)throw Error(id+'需要透明背景，普通照片请选择「照片头像」。');
 }
 return [minX,minY,maxX-minX+1,maxY-minY+1]
}
async function loadArt(file,m,position){
 if(file.size>16777216)throw Error('超过 16 MB，请缩小图片。');
 let head=new Uint8Array(await file.slice(0,12).arrayBuffer());
 let png=head[0]===137&&head[1]===80&&head[2]===78&&head[3]===71;
 if(!png&&(m>0||head[0]!==255||head[1]!==216))throw Error(m?'请上传透明 PNG 文件。':'请上传 PNG 或 JPG 文件。');
 let im;try{im=await createImageBitmap(file,{imageOrientation:'from-image'})}catch{throw Error('图片无法解码，请重新导出为 PNG 或 JPG。')}
 try{
  let w=im.width,h=im.height;
  if(m===2&&(w!==2048||h!==1536))throw Error('图集尺寸应为 2048 × 1536，当前为 '+w+' × '+h+'。');
  if(Math.min(w,h)<256||Math.max(w,h)>4096)throw Error('宽高都需在 256–4096 像素内，当前为 '+w+' × '+h+'。');
  let src=canvasOf(w,h),g=src.getContext('2d',{willReadFrequently:true});g.drawImage(im,0,0);
  if(m===0){
   let data=g.getImageData(0,0,w,h).data,found=false;
   for(let j=3;j<data.length;j+=4)if(data[j]>64){found=true;break}
   if(!found)throw Error('图片完全透明，请选择有人物的图片。');
   return {image:src,w,h}
  }
  let [x,y,a,b]=validate(src,m===2);
  if(m===2)return {image:src,w,h};
  let tile=canvasOf(256),ct=tile.getContext('2d'),k=Math.min(220/a,(position===6?142:position===5?177:214)/b);
  ct.imageSmoothingQuality='high';ct.drawImage(src,x,y,a,b,128-a*k/2,232-b*k,a*k,b*k);
  return {image:tile,w,h}
 }finally{im.close()}
}
function badge(){
 let tile=canvasOf(256),g=tile.getContext('2d');
 let size=Math.min(photo.width,photo.height)*100/+$('cropZoom').value;
 let x=(photo.width-size)*+$('cropX').value/100,y=(photo.height-size)*+$('cropY').value/100;
 g.fillStyle='#fff';g.beginPath();g.arc(128,127,106,0,Math.PI*2);g.fill();
 g.strokeStyle='#ee8db6';g.lineWidth=4;g.beginPath();g.arc(128,127,102,0,Math.PI*2);g.stroke();
 g.beginPath();g.arc(128,127,99,0,Math.PI*2);g.clip();g.imageSmoothingQuality='high';
 g.drawImage(photo,x,y,size,size,29,28,198,198);return tile
}
function assemble(){
 if(mode===2)return;
 if(mode===0&&photo)baseTile=badge();
 if(!baseTile)return;
 if(!draft||draft===saved)draft=canvasOf(2048,1536);
 let g=draft.getContext('2d');g.clearRect(0,0,2048,1536);
 for(let i=0;i<48;i++){
  let pos=extraIDs.findIndex(list=>list.includes(i));
  let im=extras[pos]||baseTile;
  if(pos===2&&!extras[2]&&extras[0]&&extras[1])im=extras[i%2];
  g.drawImage(im,i%8*256,Math.floor(i/8)*256)
 }
}
function controls(){
 $('applyRole').disabled=busy||!draft;
 $('exportRole').disabled=busy;
 $('savedRole').disabled=$('clearSaved').disabled=busy||!saved;
 $('photoPanel').hidden=mode!==0||!photo;
 $('posePanel').hidden=mode!==1||!baseTile;
 $('sheetPanel').hidden=mode!==2;
 $('dropzone').disabled=busy;
 $('dropTitle').textContent=busy?'正在检查图片…':draft?'换一张图片':'选择图片，或拖到这里';
 $('shownRole').textContent=draft?(mode===2?'待应用 · 完整图集':mode===1?'待应用 · 全身立绘，已补 '+extras.filter(Boolean).length+' 个姿势':'待应用 · 圆形头像，可拖动画面取景'):(presets[roleState]?'正在预览 · '+presets[roleState][1]:'正在预览当前自定义角色');
 $('viewport').style.cursor=photo?'move':'default';
 slotButtons.forEach((b,i)=>{let c=b.firstChild.getContext('2d');c.clearRect(0,0,80,80);b.classList.toggle('filled',!!extras[i]);if(extras[i])c.drawImage(extras[i],0,0,80,80);else{c.fillStyle='#ad7590';c.font='34px sans-serif';c.fillText('+',30,50)}});
}
function chooseMode(i){
 editId++;mode=i;slot=-1;busy=false;draft=null;photo=null;baseTile=null;extras=[];
 tabs.forEach((b,j)=>b.setAttribute('aria-selected',i===j));
 ['modeTitle','modeHint','limits'].forEach((e,j)=>$(e).textContent=hints[i][j]);
 $('roleFile').accept=i?'image/png':'image/png,image/jpeg';$('previewMode').value='0';
 message('选择图片后先预览，应用时会替换上次保存的角色。');controls()
}
const slotButtons=extraNames.map((s,i)=>{
 let b=document.createElement('button');b.append(canvasOf(80),document.createTextNode(s));b.onclick=()=>{slot=i;$('roleFile').click()};
 $('poseSlots').append(b);return b
});
async function readSelection(file){
 if(!file||busy)return;
 let id=++editId,m=mode,index=slot;slot=-1;busy=true;controls();
 try{
  const {image,w,h}=await loadArt(file,m,index);
  if(id!==editId)return;
  if(index>=0){extras[index]=image;$('previewMode').value=String(slotModes[index])}
  else{
   extras=[];baseTile=null;photo=null;draft=null;
   if(m===2)draft=image;
   else if(m===0){photo=image;$('cropZoom').value=100;$('cropX').value=$('cropY').value=50}
   else baseTile=image;
   $('previewMode').value=m===2?'3':'0'
  }
  assemble();message((index>=0?extraNames[index]+' · ':'')+w+' × '+h+(Math.min(w,h)<512?' · 建议换用更清晰的原图。':' · 检查通过，请确认预览。'))
 }catch(e){if(id===editId)message(e.message+(draft?' 保留上次预览。':''),true)}
 finally{if(id===editId){busy=false;controls()}}
}
tabs.forEach((b,i)=>b.onclick=()=>{if(mode!==i)chooseMode(i)});
$('roleFile').onchange=e=>{readSelection(e.target.files[0]);e.target.value=''};
$('dropzone').onclick=()=>{slot=-1;$('roleFile').click()};
$('dropzone').ondragover=e=>{e.preventDefault();e.currentTarget.classList.add('over')};
$('dropzone').ondragleave=e=>e.currentTarget.classList.remove('over');
$('dropzone').ondrop=e=>{e.preventDefault();e.currentTarget.classList.remove('over');slot=-1;readSelection(e.dataTransfer.files[0])};
$('resetPoses').onclick=()=>{extras=[];assemble();controls();message('已清空补充动作，保留全身立绘。')};
for(let id of ['cropZoom','cropX','cropY'])$(id).oninput=assemble;
let startCrop;
$('viewport').onpointerdown=e=>{
 if(!photo)return;if(+$('cropZoom').value===100&&photo.width===photo.height){$('cropZoom').value=120;assemble()}startCrop=[e.clientX,e.clientY,+$('cropX').value,+$('cropY').value];e.target.setPointerCapture(e.pointerId)
};
$('viewport').onpointermove=e=>{
 if(!startCrop||!photo)return;
 let size=Math.min(photo.width,photo.height)*100/+$('cropZoom').value;
 let ratio=100*size/($('viewport').clientWidth*.65);
 if(photo.width>size)$('cropX').value=startCrop[2]-(e.clientX-startCrop[0])*ratio/(photo.width-size);
 if(photo.height>size)$('cropY').value=startCrop[3]-(e.clientY-startCrop[1])*ratio/(photo.height-size);
 assemble()
};
$('viewport').onlostpointercapture=()=>startCrop=null;
$('backdrop').onclick=()=>$('viewport').classList.toggle('dark');
function viewFrame(now){
 if(!studio.open)return;
 let g=$('viewport').getContext('2d'),r=+$('previewMode').value;
 let ms=({3:620,16:400,6:850,10:3000,13:950})[r]||2350;
 g.clearRect(0,0,520,520);draw(g,260,445,430,r,now%ms*12/ms,false,true,draft||sheet);
 requestAnimationFrame(viewFrame)
}
$('customize').onclick=()=>{chooseMode(0);desk.classList.remove('live');release();active=false;studio.showModal();requestAnimationFrame(viewFrame)};
$('dismiss').onclick=()=>studio.close();
studio.onclose=()=>{editId++;photo=baseTile=draft=null;extras=[];active=false;idle=performance.now();anim=null;tx=cx=w/2;ty=cy=h*.55;desk.classList.remove('live')};
const presets={cat0:[cat0,'黑猫'],cat1:[cat1,'橘猫'],star:[star,'小猫娘'],builtin:[builtIn,'小猫娘 Cosplay'],portrait:[null,'原照']};
palImages.forEach((im,i)=>presets['pal'+i]=[im,palNames[i]]);
const wardrobe=$('wardrobe');
let summon=2,right=null;
try{
 let s=localStorage.getItem('banban-summon');if(['2','3','0'].includes(s))summon=+s;
 let z=Number(localStorage.getItem('banban-size'));if(z>=92&&z<=300)$('size').value=z;
}catch{}
$('size').addEventListener('input',()=>{try{localStorage.setItem('banban-size',$('size').value)}catch{}});
function gestureLabel(){
 const info=summon===2?'双击右键唤出面板':summon===3?'连按三次右键唤出面板':'点击角色库打开面板';
 $('hintText').textContent=$('howGesture').textContent=info;
 $('launch').textContent=info+'，拖动图标试试'
}
gestureLabel();
function panelInfo(){
 let active=$('allRoles').querySelector('[aria-pressed=true] canvas'),g=$('panelArt').getContext('2d');
 g.clearRect(0,0,224,224);
 if(active)g.drawImage(active,0,0);else g.drawImage(sheet,1024,256,256,256,0,0,224,224);
 $('panelName').textContent=presets[roleState]?.[1]||'自定义角色';
 $('panelName').classList.toggle('long',roleState==='builtin');
 $('panelStatus').textContent=paused?'已暂停':'正在陪伴';
 $('panelStatus').classList.toggle('away',paused);
 $('panelPause').textContent=paused?'▶':'Ⅱ';
 $('panelPause').setAttribute('aria-label',paused?'继续陪伴':'暂停陪伴')
}
function prefsMode(yes){
 $('prefsTab').setAttribute('aria-pressed',yes);$('rolesTab').setAttribute('aria-pressed',!yes);
 $('allRoles').hidden=yes;$('preferences').hidden=!yes;
 if(!yes)return;
 let area=$('preferences');area.replaceChildren();
 function row(id,name,labels,choice,onSelect){
   let box=document.createElement('div'),group=document.createElement('div');
   group.className='prefChoices';group.id=id;
   labels.forEach((label,i)=>{
     let b=document.createElement('button');b.textContent=label;b.setAttribute('aria-pressed',i===choice);
     b.onclick=()=>{onSelect(i);for(const c of group.children)c.setAttribute('aria-pressed',c===b)};
     group.append(b)
   });box.append(document.createTextNode(name),group);area.append(box)
 }
 row('panelGesture','唤出面板',['双右击','三右击','关闭'],[2,3,0].indexOf(summon),i=>{summon=[2,3,0][i];right=null;gestureLabel();try{localStorage.setItem('banban-summon',summon)}catch{}});
 row('panelPointer','指针样式',['镜片','光球','光碟','系统'],+tipStyle.value,i=>{tipStyle.value=i;tipStyle.onchange()});
 row('panelFeel','跟随手感',['紧跟','灵动','柔和'],$('feel').selectedIndex,i=>{$('feel').selectedIndex=i;$('feel').onchange()});
 row('panelSize','角色大小',['小巧','标准','大号'],+$('size').value<146?0:+$('size').value>220?2:1,i=>{$('size').value=[116,176,248][i];$('size').dispatchEvent(new Event('input'))});
 row('panelTheme','桌面主题',['晨光','星夜'],skin,i=>color(i));
}
function openQuick(e){
 right=null;anim=null;release();active=false;panelInfo();prefsMode(false);
 wardrobe.style.margin='auto';wardrobe.style.inset='0';wardrobe.showModal();
 if(e&&innerWidth>620&&innerHeight>560){
    let pw=wardrobe.offsetWidth,ph=wardrobe.offsetHeight;
    wardrobe.style.margin='0';wardrobe.style.inset=limit(e.clientY-64,8,innerHeight-ph-8)+'px auto auto '+limit(e.clientX+pw+24>innerWidth?e.clientX-pw-14:e.clientX+14,8,innerWidth-pw-8)+'px'
 }
}
$('library').onclick=()=>openQuick();
$('rolesTab').onclick=()=>prefsMode(false);
$('prefsTab').onclick=$('panelHint').onclick=()=>prefsMode(true);
$('panelPause').onclick=()=>{pause();panelInfo()};
$('panelDone').onclick=()=>wardrobe.close();
$('panelUpload').onclick=()=>$('addRole').click();
const cancelRight=()=>{right=null},nearRight=e=>Math.abs(e.clientX-right.x)<=7&&Math.abs(e.clientY-right.y)<=7;
desk.addEventListener('mousedown',e=>{
 if(!summon||e.button!==2||e.buttons!==2||studio.open||wardrobe.open||down)return cancelRight();
 if(!right||!nearRight(e)||e.timeStamp-right.last>500)right={x:e.clientX,y:e.clientY,count:0};
 right.start=e.timeStamp;right.held=true
},true);
desk.addEventListener('mousemove',e=>{if(right&&!nearRight(e))cancelRight()},true);
desk.addEventListener('mouseup',e=>{
 if(!right||!right.held||e.button!==2||!nearRight(e)||e.timeStamp-right.start>340)return cancelRight();
 right.last=e.timeStamp;right.held=false;
 if(++right.count===summon)openQuick(e)
},true);
window.addEventListener('blur',cancelRight);desk.addEventListener('mouseleave',cancelRight);
desk.addEventListener('wheel',cancelRight);
wardrobe.oncontextmenu=e=>e.preventDefault();
$('wardrobeClose').onclick=()=>wardrobe.close();
wardrobe.onclick=e=>{if(e.target===wardrobe&&e.clientX!==0){let r=wardrobe.getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)wardrobe.close()}};
$('addRole').onclick=()=>{wardrobe.close();$('customize').click()};
function markChoice(){
 document.querySelectorAll('#characters [data-key],#allRoles [data-key]').forEach(b=>b.setAttribute('aria-pressed',String(b.dataset.key===roleState)));
 let active=$('allRoles').querySelector('[aria-pressed=true] canvas'),g=$('activeThumb').getContext('2d');
 g.clearRect(0,0,96,96);if(active)g.drawImage(active,0,0,96,96);else g.drawImage(sheet,1024,256,256,256,0,0,96,96);
 $('currentRole').textContent=(presets[roleState]?.[1]||'我的')+' · 角色库'
}
function makeChoices(){
 for(const key of [...palImages.map((_,i)=>'pal'+i),'cat0','cat1','star','builtin','portrait']){
   const [im,name]=presets[key],c=canvasOf(224),g=c.getContext('2d'),b=document.createElement('button');
   if(key==='portrait')g.drawImage(originalPhoto,23,23,178,178);
   else if(feline(im))g.drawImage(im,0,0,192,192,0,0,224,224);
   else g.drawImage(im,palImages.includes(im)?0:1024,palImages.includes(im)?0:256,256,256,0,0,224,224);
   b.dataset.key=key;b.append(c,document.createTextNode(key==='builtin'?'小猫娘\nCosplay':name));
   b.onclick=async()=>{
     wardrobe.close();
     if(key==='portrait')await showPortrait();else install(im,key);
     active=false;tx=cx=w/2;ty=cy=h*.55;anim=null;if(key!=='portrait')play(7,true)
   };
   $('allRoles').insertBefore(b,$('addRole'))
 }
 for(const [key,[src,title]] of Object.entries(presets)){
  if(key.startsWith("pal"))continue;
  let b=document.createElement('button'),c=canvasOf(96);b.dataset.key=key;b.append(c,document.createTextNode(title));
  let g=c.getContext('2d');g.imageSmoothingQuality='high';
  if(feline(src))g.drawImage(src,25,22,144,144,0,0,96,96);
  else if(key==='portrait')g.drawImage(originalPhoto,0,0,96,96);
  else if(key==='star')g.drawImage(src,4*256+50,256+15,156,156,0,0,96,96);
  else g.drawImage(src,4*256+96,256+18,72,72,0,0,96,96);
  b.onclick=async()=>{if(key==='portrait')await showPortrait();else install(src,key);active=false;desk.classList.remove('live');tx=cx=w/2;ty=cy=h*.55;anim=null;if(key!=='portrait')play(7,true)};
  $('characters').insertBefore(b,$('feel'))
 }
 try{$('feel').value=localStorage.getItem('feiling-feel')||'25'}catch{}
 $('feel').onchange=()=>{try{localStorage.setItem('feiling-feel',$('feel').value)}catch{}};
 markChoice()
}
let customHand=[212,128];
function measureHand(im){
 if(!im.getContext)return [212,128];
 const data=im.getContext('2d').getImageData(512,512,256,256).data;
 for(let x=254;x>=100;x--){
  let count=0,sum=0;
  for(let y=38;y<207;y++)if(data[(y*256+x)*4+3]>135){count++;sum+=y}
  if(count>=5)return [x,sum/count];
 }
 return [212,128]
}
function install(im,kind){const idx=palImages.indexOf(im);customHand=idx<0?measureHand(im):palHands.slice(2*idx,2*idx+2);try{localStorage.setItem('feiling-active',kind);localStorage.setItem("feiling-portrait",kind==="portrait"?"1":"0")}catch{}sheet=im;roleState=kind;markChoice();
 const badge=kind==='portrait'||kind==='photo';desk.classList.toggle('badgeMode',badge);
 color(skin);$('launch').hidden=true;idle=performance.now()}
async function commit(im,kind){
 if(busy)return;
 busy=true;controls();let msg='角色已应用，已在本机保存。';
 try{let png=await blobOf(im);await roleDB('put',{png,kind,enabled:true});saved=im;savedKind=kind}
 catch{msg='已在本页应用。浏览器未保存，请导出 PNG 备份。'}
 install(im,kind);busy=false;studio.close();announce(msg)
}
$('applyRole').onclick=()=>{if(draft)commit(draft,['photo','single','atlas'][mode])};
$('savedRole').onclick=()=>{if(saved)commit(saved,savedKind)};
const originalPhoto=new Image();originalPhoto.src='data:image/png;base64,__PORTRAIT__';
async function showPortrait(){
 await originalPhoto.decode();
 const c=canvasOf(2048,1536),g=c.getContext('2d');
 for(let i=0;i<48;i++)g.drawImage(originalPhoto,i%8*256,Math.floor(i/8)*256);
 install(c,'portrait');
}
$('originalPhoto').onclick=async()=>{if(busy)return;await showPortrait();studio.close();announce('已切换为原照头像，保留上次上传的角色。')};
$('stdRole').onclick=async()=>{
 if(busy)return;
 let msg='已恢复默认小猫娘 Cosplay。';
 try{if(saved)await roleDB('put',{png:await blobOf(saved),kind:savedKind,enabled:false})}catch{msg='仅本次恢复，未能保存偏好。'}
 install(builtIn,'builtin');studio.close();announce(msg)
};
$('backToFull').onclick=()=>$('stdRole').click();
$('clearSaved').onclick=async()=>{
 if(!confirm('清除这个浏览器里的角色副本并恢复小猫娘 Cosplay？原图片不会删除。'))return;
 try{await roleDB('delete');saved=null;install(builtIn,'builtin');studio.close();announce('已清除本地角色副本。')}
 catch{message('无法清除副本，请检查浏览器存储权限。',true)}
};
async function exportSheet(src,name){
 try{
  if(palImages.includes(src)){
    const c=canvasOf(2048,1536),g=c.getContext('2d');
    palCells.forEach((n,i)=>g.drawImage(src,n%4*256,(n>>2)*256,256,256,i%8*256,(i>>3)*256,256,256));src=c;
  }
  if(feline(src)){
    const c=canvasOf(2048,1536),ct=c.getContext('2d');
    const rr=[3,3,3,3,16,16,16,16,5,5,5,17,0,0,6,11,6,6,8,13,1,1,14,9,12,19,19,19,20,10,10,21,21,21,12,13,2,2,2,2,15,15,15,15,4,4,4,4];
    const ff=[0,3,6,9,0,3,6,9,3,0,9,3,0,9,4,5,2,5,3,5,3,9,3,4,4,2,5,10,4,0,6,1,5,9,6,6,0,3,6,9,0,3,6,9,0,3,6,9];
    rr.forEach((row,i)=>{const x=i%8*256,y=(i>>3)*256;ct.save();ct.beginPath();ct.rect(x,y,256,256);ct.clip();ct.drawImage(src,ff[i]*192,row*192,192,192,x,y+17,256,256);ct.restore()});src=c;
  }
  if(src===builtIn||src===star){const c=canvasOf(2048,1536);c.getContext('2d').drawImage(src,0,0);src=c}
  download(await blobOf(src),name);message('PNG 已准备好，请在下载目录查看。')
 }catch(e){message('导出失败，请检查下载权限。',true)}
}
$('exportRole').onclick=()=>exportSheet(draft||sheet,'我的光标角色.png');
$('sample').onclick=()=>exportSheet(builtIn,'小猫娘Cosplay-48格示例.png');
$('template').onclick=()=>{let a=document.createElement('a');a.href='data:image/png;base64,__GRID__';a.download='48格-绘制底稿.png';a.click()};
async function restoreRole(){
 try{
  let fixed=false;
  try{
   const key=localStorage.getItem('feiling-active')||(localStorage.getItem('feiling-portrait')==='1'?'portrait':null);
   if(presets[key]&&!studio.open){fixed=true;if(key==='portrait')await showPortrait();else install(presets[key][0],key)}
  }catch{}
  let entry=await roleDB('get');
  if(!entry?.png){if(!fixed&&!studio.open&&roleState==='builtin')install(palImages[0],'pal0');return}
  let {image}=await loadArt(entry.png,2,-1);saved=image;savedKind=entry.kind;
  if(!fixed&&entry.enabled&&roleState==='builtin'&&!studio.open)install(saved,savedKind);
  if(studio.open)controls()
 }catch{}
}
Promise.all([builtIn,cat0,cat1,star,originalPhoto,...palImages].map(i=>i.decode())).then(restoreRole);
