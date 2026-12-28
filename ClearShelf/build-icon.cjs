const fs=require("node:fs")
const colors=[...fs.readFileSync(__dirname+"/public/logo.svg","utf8").matchAll(/stroke="#(\w{6})"/g)].map(m=>parseInt(m[1],16))
const sizes=[16,20,24,32,40,48,64,96,128,256]
const header=Buffer.alloc(6+16*sizes.length)
header[2]=1;header[4]=sizes.length
let offset=header.length
const images=sizes.map((n,i)=>{
 const stride=Math.ceil(n/32)*4
 const b=Buffer.alloc(40+n*n*4+n*stride)
 b.writeUInt32LE(40);b.writeUInt32LE(n,4);b.writeUInt32LE(n*2,8);b[12]=1;b[14]=32
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
  let hits=0,green=0
  for(let a=0;a<8;a++)for(let c=0;c<8;c++){
   const u=(x+(a+.5)/8)/n-.5,v=(y+(c+.5)/8)/n-.5,r=Math.hypot(u,v)
   if(r>.49||r<(n<=24?.25:.285))continue
   hits++;if(u>Math.abs(v))green++
  }
  const p=40+4*(y*n+x)
  if(!hits){b[40+n*n*4+y*stride+(x>>3)]|=128>>(x%8);continue}
  for(let k=0;k<3;k++)b[p+k]=Math.round(colors.reduce((s,t,j)=>s+((t>>(8*k))&255)*(j?green:hits-green),0)/hits)
  b[p+3]=Math.round(hits*255/64)
 }
 const d=6+16*i
 header[d]=header[d+1]=n%256;header[d+4]=1;header[d+6]=32
 header.writeUInt32LE(b.length,d+8);header.writeUInt32LE(offset,d+12);offset+=b.length
 return b
})
fs.writeFileSync(__dirname+"/logo.ico",Buffer.concat([header,...images]))
