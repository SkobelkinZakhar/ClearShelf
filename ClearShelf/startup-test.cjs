// Run after npm run build. All requests and protocol launches stay in this fixture.
const fs = require('node:fs')
const path = require('node:path')
const {spawnSync} = require('node:child_process')
process.chdir(__dirname)
const dir = path.resolve('bin', 'startup-test')
fs.mkdirSync(dir,{recursive:true})
const html = path.join(dir,'index.html')
const edge = path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe')
async function exercise(){
 const sleep=ms=>new Promise(r=>setTimeout(r,ms))
 const find=s=>document.querySelector(s)
 async function until(f,label){
  for(let i=0;i<80;i++){if(f())return;await sleep(50)}
  throw Error(label+' '+window.failure+' '+document.body.innerText.slice(0,350))
 }
 if(window.reloading){
  await until(()=>find('.connectCard button.active')?.innerText.includes('снова'),'reload')
  if(find('.connected'))throw Error('reused session')
  window.allowed=true
  find('.connectCard button.active').click()
  await until(()=>find('.connected.ready'),'reconnect')
  return 'PASS'
 }
 await until(()=>document.documentElement.lang==='en' && find('h1')?.innerText==='Apps','default English')
 await until(()=>find('a[href^="clearshelf:"]'),'no startup action')
 find('a[href^="clearshelf:"]').click()
 await until(()=>find('.connectCard progress'),'no waiting state')
 if(!find('a[download],a[href$=".exe"]'))throw Error("missing alternative download")
 find('.connectCard button').click()
 await until(()=>!find('.connectCard progress'),'cancel launch')
 find('a[href^="clearshelf:"]').click()
 await sleep(7900)
 await until(()=>find('[role=alert]')&&!find('.connected'),'timeout')
 window.answer=true
 window.dispatchEvent(new Event('focus'))
 await until(()=>find('.connectCard button.active'),'no connect')
 find('.connectCard button.active').click()
 await until(()=>find('[role=alert]')?.innerText.includes('cancelled'),'decline')
 window.allowed=true
 find('.connectCard button.active').click()
 await until(()=>find('.connected.ready'),'session')
 find('.toolsBottom button').click()
 await until(()=>find('.previewTable'),'settings')
 const links=[...document.querySelectorAll('.projectLinks a')]
 const paths=['','/issues/new?template=bug.md','/issues/new?template=idea.md']
 if(links.length!==3||links.some((a,i)=>a.href!=='https://github.com/SkobelkinZakhar/ClearShelf'+paths[i]||a.target!=='_blank'||!a.relList.contains('noreferrer')))throw Error('project links')
 for(const code of ['zh','de','es','fr','en','ru']){
  const picker=find('.languagePicker')
  picker.value=code
  picker.dispatchEvent(new Event('change',{bubbles:true}))
  await until(()=>document.documentElement.lang===code && !picker.disabled,'language '+code)
  if(code==='zh' && find('h1').innerText!=='设置')throw Error('Chinese settings')
 }
 find('aside button').click()
 await until(()=>find('.connected.ready'),'return')
 window.answer=false
 window.dispatchEvent(new Event('focus'))
 await until(()=>find('.connected.offline'),'stale session')
 location.reload()
 return new Promise(()=>{})
}
fs.writeFileSync(html,`<!doctype html><meta charset="utf-8"><div id="root"></div><script>
window.reloading=performance.getEntriesByType('navigation')[0]?.type==='reload'
if(!window.reloading)localStorage.setItem('cs-prefs','{}')
window.answer=window.reloading
window.onerror=(msg,url,line,col,error)=>window.failure=String(error?.stack||msg).slice(0,260)
document.addEventListener('click',e=>{if(e.target.closest('a'))e.preventDefault()})
window.fetch=async url=>{
 if(!window.answer)throw Error('offline')
 const route=new URL(url).pathname
 if(route==='/status')return new Response('ClearShelf 0.31')
 if(route==='/connect')return new Response('A'.repeat(64),{status:window.allowed?200:403})
 if(route==='/progress')return Response.json({visited:5})
 if(route==='/disk-progress')return Response.json([])
 if(route==='/list')return Response.json({mode:'manage',rows:[],errors:0})
 return Response.json({})
}
</script><script src="../../public/app.js"></script>
<script>(${exercise})().then(v=>document.title=v,e=>document.title=e.message)</script>`)
const args=['--headless','--disable-gpu','--no-first-run','--disable-background-networking',
 '--user-data-dir='+path.join(dir,'profile'),'--virtual-time-budget=30000','--dump-dom',require('node:url').pathToFileURL(html).href]
const run=spawnSync(edge,args,{encoding:'utf8',timeout:45000,windowsHide:true})
const result=run.stdout?.match(/<title>(.*?)<\/title>/s)?.[1]
console.log(result||run.error||run.stderr.slice(-500))
if(result!=='PASS')process.exitCode=1
