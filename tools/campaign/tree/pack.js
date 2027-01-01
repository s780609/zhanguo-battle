// 重算大地圖上樹的圖：node tools/campaign/tree/pack.js Assets/Resources/Art/realmtree.bytes
// tree.html 畫四種樹加一棵枯樹（上半顏色、下半法線），這裡縮成 1280 × 512 的 RGBA 原始像素。
const{chromium}=require('playwright'),fs=require('fs');(async()=>{const b=await chromium.launch(),p=await b.newPage();await p.goto('file://'+__dirname+'/tree.html');await p.waitForFunction(()=>document.title=='done');const d=(await p.evaluate(()=>document.querySelector('canvas').toDataURL('image/png'))).split(',')[1];
// 縮成一半；透明處填上附近葉子的顏色，遠看縮小時才不會發黑
const o=await p.evaluate(async d=>{const im=new Image();im.src='data:image/png;base64,'+d;await im.decode();const c=document.createElement('canvas');c.width=1280;c.height=512;const g=c.getContext('2d');g.imageSmoothingQuality='high';g.drawImage(im,0,0,1280,512);const q=g.getImageData(0,0,1280,512),a=q.data;
let has=new Uint8Array(1280*512);for(let i=0;i<has.length;i++)has[i]=a[i*4+3]>40?1:0;for(let r=0;r<40;r++){const n=has.slice();for(let y=0;y<512;y++)for(let x=0;x<1280;x++){const i=y*1280+x;if(has[i])continue;let s=[0,0,0],k=0;for(const[u,v]of[[1,0],[-1,0],[0,1],[0,-1]]){const X=x+u,Y=y+v;if(X<0||Y<0||X>1279||Y>511||(X>>8)!=(x>>8)||(Y>>8)!=(y>>8))continue;const j=Y*1280+X;if(has[j]){k++;for(let e=0;e<3;e++)s[e]+=a[j*4+e]}}if(k){for(let e=0;e<3;e++)a[i*4+e]=s[e]/k;n[i]=1}}has=n}
return Array.from(a)},d);await b.close();fs.writeFileSync(process.argv[2],Buffer.from(o))})()
