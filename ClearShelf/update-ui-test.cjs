const fs=require('node:fs'),path=require('node:path')
const {spawnSync}=require('node:child_process')
const dir=path.resolve('bin','startup-test')
fs.mkdirSync(dir,{recursive:true})
const html=path.join(dir,'update.html')
async function run(level){
 const wait=async(test)=>{for(let i=0;i<100;i++){if(test())return;await new Promise(r=>setTimeout(r,25))}throw Error(document.body.innerText.slice(0,400))}
 const dialog=()=>document.querySelector('dialog[open]')
 const banner=()=>document.querySelector('.releaseNotice')
 const click=(label)=>[...document.querySelectorAll('button')].find(x=>x.textContent.trim()===label).click()
 await wait(()=>window.checked && document.querySelector('h1'))
 if(level==='critical'){
  await wait(dialog)
  if(!dialog().innerText.includes('Compatibility fix'))throw Error('Missing notes')
  click('Close')
 }else if(level==='important'){
  await wait(banner)
  click('Remind me in 24 hours')
  await wait(()=>!banner()&&localStorage.getItem('cs-prefs')?.includes('v0.33.0'))
 }else if(dialog()||banner())throw Error('Normal update interrupted startup')
 document.querySelector('.toolsBottom button').click()
 await wait(()=>document.querySelector('.selfUpdate button:not([disabled])'))
 click('Check for updates')
 await wait(dialog)
 if(!dialog().innerText.includes('0.32.0')||!dialog().innerText.includes('v0.33.0'))throw Error('Missing versions')
 if(!dialog().querySelector('a[href$="/releases/tag/v0.33.0"]'))throw Error('Missing release link')
}
for(const level of ['normal','important','critical']){
 fs.writeFileSync(html,`<!doctype html><meta charset="utf-8"><link rel="stylesheet" href="../../public/style.css"><div id="root"></div><script>
 localStorage.setItem('cs-prefs','{}')
 window.fetch=async url=>{
  if(String(url).startsWith('https://api.github.com/')){
   window.checked=true
   return Response.json({tag_name:'v0.33.0',body:'<!-- clearshelf-update: ${level} -->\\nCompatibility fix'})
  }
  throw Error('offline fixture')
 }
 </script><script src="../../public/app.js"></script><script>
 (${run})("${level}").then(()=>document.title='PASS',e=>document.title=e.message)
 </script>`)
 const edge=path.join(process.env['ProgramFiles(x86)'],'Microsoft/Edge/Application/msedge.exe')
 const result=spawnSync(edge,['--headless','--disable-gpu','--no-first-run','--disable-background-networking','--user-data-dir='+path.join(dir,'update-profile-'+process.pid+'-'+level),'--virtual-time-budget=12000','--dump-dom',require('node:url').pathToFileURL(html).href],{encoding:'utf8',timeout:20000,windowsHide:true})
 const title=result.stdout?.match(/<title>(.*?)<\/title>/s)?.[1]
 console.log(level,title||result.error||result.stderr?.slice(-500))
 if(title!=='PASS')process.exitCode=1
}


