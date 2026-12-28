import {buildVersion,latestRelease,notification} from "./updates"
import {languages,selectLanguage,t} from "./lang"
import {useEffect,useState,useRef,useLayoutEffect} from "react"
import {createRoot} from "react-dom/client"

type Row={reviewCommand?:string,folderDate?:string,category?:string,platform?:string,everyone?:boolean,force?:boolean,after?:boolean,measure?:boolean,measured?:boolean,clean?:boolean,key:string,name:string,publisher:string,size:string,kb:number,date:string,version:string,scope:string,kind:string,available:boolean,group:string,route:string,issue:string,explanation:string}
type Data={appVersion?:string,displayVersion?:string,mode:"demo"|"preview"|"manage",rows:Row[],errors:number}
const web=location.hostname!=="127.0.0.1"
const token=web?null:location.hash.slice(1)||sessionStorage.getItem("session")
if(token){sessionStorage.setItem("session",token);history.replaceState(null,"","/")}
let lost=""
function disconnect(reason:string):never{
 if(!lost){lost=reason;window.dispatchEvent(new Event("disconnected"))}
 throw Error(lost)
}
async function request(path:string,signal?:AbortSignal,body?:string){
 if(web&&(!access||path.startsWith("prefs")))return webRequest(path)
 if(lost)throw Error(lost)
 const res=await fetch(web?full+(path==="status"?"machine":path):"/"+path,{method:"POST",signal,body,headers:{Authorization:"Bearer "+(web?access:token)}}).catch(e=>{if(signal?.aborted)throw e;return disconnect(t("Нет связи с локальным помощником. Запустите ClearShelf и подключитесь снова."))})
 if(res.status===403)disconnect(t("Сеанс завершён. Подключитесь снова."))
 if(res.status===412)throw Error(t("Подтверждения снова включены. Повторите выбор."))
 if(!res.ok) throw Error(res.status===409?t("Операция уже выполняется"):t("Сеанс изменился. Откройте ClearShelf заново."))
 return res.json()
}
const pageNames=["Программы","Игры","Компоненты","Очистка","История","Настройки","Резервные копии","Место на диске"]
const groups=["apps","games","system","leftovers"]
const paths=[
 "M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z",
 "M7 6h10q3 0 4 5l1 6q0 5-6-1H8q-6 6-6 1l1-6q1-5 4-5 M6 11h4m-2-2v4m7-1h.2m2-2h.2",
 "M12 2l9 4v6q-1 6-9 10Q4 18 3 12V6z M8 12l3 3 5-6",
 "M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7m4-7v7",
 "M3 10a9 9 0 1 1 2 8M3 4v6h6M12 7v5l4 2",
 "M3 10a9 9 0 0 1 16-4l2 3m0-6v6h-6M21 14a9 9 0 0 1-16 4l-2-3m0 6v-6h6",
 "M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0m-2 5 6 6",
 "M4 7l8-4 8 4-8 4zM4 12l8 4 8-4M4 17l8 4 8-4",
 "M7 17L17 7M7 7h10v10",
 "M3 6h4m4 0h10M3 18h10m4 0h4M7 4h4v4H7zM13 16h4v4h-4z"
]
function Glyph({n}:{n:number}){return <svg width="19" height="19" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={paths[n]}/></svg>}
const bytes=(kb:number)=>kb? (kb>=1048576?(kb/1048576).toLocaleString(document.documentElement.lang,{maximumFractionDigits:1})+" "+t("ГБ"):Math.ceil(kb/1024)+" "+t("МБ")):"—"
const total=(list:Row[])=>bytes(list.reduce((v,r)=>v+r.kb,0))
type Info={diagnostic?:string,backup:string,folder:string,file?:string,folders:string[],registry:string}
const defaults={snooze:"",language:"en",theme:"system",confirm:true,compact:true,measure:true,icons:true,approximate:true,denseDisk:true}
type Backup={category:string,suggested:boolean,key:string,name:string,file:string,size:number,created:string,recent:boolean}
type Actions=Record<string,()=>void>
function context(event:React.MouseEvent,actions:Actions){
 event.preventDefault()
 event.stopPropagation()
 window.dispatchEvent(new CustomEvent("shelfMenu",{detail:{x:event.clientX,y:event.clientY,actions}}))
}
function Menu(){
 const [menu,set]=useState<{x:number,y:number,actions:Actions}>()
 useEffect(()=>{
  const open=(event:Event)=>set((event as CustomEvent).detail)
  const close=()=>set(undefined)
  const escape=(event:KeyboardEvent)=>{if(event.key==="Escape")close()}
  window.addEventListener("shelfMenu",open)
  window.addEventListener("click",close)
  window.addEventListener("scroll",close,true)
  window.addEventListener("keydown",escape)
  return ()=>{window.removeEventListener("shelfMenu",open);window.removeEventListener("click",close);window.removeEventListener("scroll",close,true);window.removeEventListener("keydown",escape)}
 },[])
 return menu?<div role="menu" className="popup" style={{left:Math.min(menu.x,innerWidth-255),top:Math.max(0,Math.min(menu.y,innerHeight-Object.keys(menu.actions).length*34-48))}}>
 {Object.entries(menu.actions).map(([label,action])=><button role="menuitem" className={label.startsWith("В корзину")?"danger":""} key={label} onClick={action}><span aria-hidden="true">{label.startsWith("Копировать")?"\uE8C8":label.startsWith("В корзину")?"\uE74D":label.startsWith("Создать")?"\uE8F4":label==="Сведения"?"\uE946":/Открыть|Показать/.test(label)?"\uE8B7":"\uE73E"}</span>{t(label)}</button>)}</div>:null
}
function DialogFrame({cancel,children}:{cancel:()=>void,children:React.ReactNode}){
 const ref=useRef<HTMLDialogElement>(null)
 useLayoutEffect(()=>{ref.current?.showModal()},[])
 return <dialog ref={ref} className="shade" onCancel={cancel} aria-label="ClearShelf">
  <div role="dialog" aria-modal="true">{children}</div>
 </dialog>
}
function Modal({title,label,cancel,accept,children,disabled=false}:{title:string,label:string,cancel:()=>void,accept:()=>void,children:React.ReactNode,disabled?:boolean}){
 return <DialogFrame cancel={cancel}><h2>{title}</h2>{children}
   <div className="controls"><button onClick={cancel}>{t("Отмена")}</button>
    <button className="active" disabled={disabled} onClick={accept}>{label}</button>
   </div>
 </DialogFrame>
}
function SortLabel({label,active,descending,click}:{label:string,active:boolean,descending:boolean,click:()=>void}){
 return <button className="sortLabel" onClick={click} aria-label={t("Сортировка:")+" "+label}>{label} {active?(descending?"↓":"↑"):"↕"}</button>
}
function Backups({mode,temp=false,extra}:{temp?:boolean,extra?:React.ReactNode,mode:Data["mode"]}){
 const [items,set]=useState<Backup[]>([])
 const [keys,choose]=useState<string[]>([])
 const [message,tell]=useState("")
 const [busy,lock]=useState(false)
 const [asking,ask]=useState(false)
 const [all,setAll]=useState(true)
 
 const shown=items
 const picked=items.filter(a=>keys.includes(a.key))
 async function refresh(){
  lock(true)
  try{const next:Backup[]=await request(temp?"temporary":"backups");set(next);choose([])}catch{tell(t("Не удалось получить список. Попробуйте обновить список."))}
  finally{lock(false)}
 }
 useEffect(()=>{refresh()},[])
 async function recycle(accepted=false){
  if(!keys.length||keys.length>400)return
  if(!accepted){setAll(false);ask(true);return}
  lock(true)
  try{
   const count=await request(temp?"trash?reviewed=1":"recycle?reviewed=1",undefined,JSON.stringify(keys))
   tell(count?(mode==="demo"?t("Имитация очистки ·")+" ":t("Перенесено в корзину ·")+" ")+count:t("Файлы не удалены"))
  }catch{tell(t("Не удалось завершить очистку. Проверьте список файлов."))}
  await refresh()
 }
 return <>
 {asking&&<Modal title={all?t("Выбрать резервные копии?"):mode==="demo"?t("Имитировать очистку?"):t("Переместить в корзину?")}
  cancel={()=>ask(false)} accept={()=>{ask(false);if(all)choose(items.slice(0,400).map(a=>a.key));else recycle(true)}}
  label={all?t("Выбрать все"):mode==="demo"?t("Имитировать"):t("В корзину")}>
  <p>{t("Файлов ·")} {all?Math.min(items.length,400):keys.length}</p>
  {!temp&&<div className="explain">{t("Недавних копий ·")} {(all?items.slice(0,400):picked).filter(a=>a.recent).length}{t(". Если недавно удаляли программы, сначала проверьте, что всё работает.")}</div>}
  {temp&&<p>{t("Выбрано")} {volume(picked.reduce((n,f)=>n+f.size,0))}{t(". Закройте приложения, которым могут понадобиться эти файлы.")}</p>}
 </Modal>} {temp?<p className="caution">{t("Старше 7 дней · автовыбор отмечает до 400 временных файлов и файлов кэша DirectX. Журналы и дампы выбираются вручную.")}</p>:<p className="caution"><b>{t("Если недавно удаляли программы, сначала проверьте, что всё работает.")}</b><br/>{t("Копии восстанавливают только записи реестра. Недавние копии помечены и не входят в автовыбор.")}</p>}

 <section>{mode!=="preview"&&<input aria-label={t("Выбрать все до 400")} type="checkbox" disabled={busy||!items.length} checked={!!items.length&&keys.length===Math.min(items.length,400)} onChange={e=>{if(!e.target.checked)choose([]);else if(temp)choose(items.slice(0,400).map(a=>a.key));else{setAll(true);ask(true)}}}/>}{temp&&mode!=="preview"&&<>
 <button disabled={busy} onClick={()=>{choose(items.filter(a=>a.suggested).slice(0,400).map(a=>a.key))}}>{t("Автовыбор")}</button>
 <button disabled={busy} onClick={()=>choose(shown.slice(0,400).map(a=>a.key))}>{t("Выбрать до 400")}</button></>}{!temp&&mode!=="preview"&&<button disabled={busy} onClick={()=>choose(items.filter(a=>!a.recent).slice(0,400).map(a=>a.key))}>{t("Выбрать старше 7 дней")}</button>}
 {!temp&&mode!=="preview"&&<button disabled={busy||!items.length||items.length>400} onClick={()=>{setAll(true);ask(true)}}>{t("Выбрать все")}</button>}
 <button disabled={busy} onClick={()=>choose([])}>{t("Снять отметки")}</button><button disabled={busy} onClick={refresh}>{t("Обновить")}</button></section>
 <article className="cleanupList">{extra&&<h2>{t("Быстрая очистка")}</h2>}{(temp?Array.from(new Set(items.map(a=>a.category))):[""]).map(category=>{const group=temp?shown.filter(a=>a.category===category):shown;const entries=group.map(a=><label className="backup" key={a.key} onContextMenu={e=>context(e,{"Копировать путь":()=>navigator.clipboard.writeText(a.file),...(mode!=="preview"?{"Выбрать":()=>choose([a.key])}:{})})}>
 <input type="checkbox" disabled={busy||mode==="preview"} checked={keys.includes(a.key)} onChange={e=>choose(e.target.checked?[...keys,a.key]:keys.filter(k=>k!==a.key))}/>
 <span><b>{a.name}</b> {a.recent&&<em>{t("Недавняя")}</em>}<small style={{overflowWrap:"anywhere"}}>{a.file}</small></span><span>{new Date(a.created).toLocaleString(document.documentElement.lang)}<small>{Math.ceil(a.size/1024)} {t("КБ")}</small></span></label>);return temp?<details key={category}><summary><input type="checkbox" disabled={busy||mode==="preview"} checked={group.every(a=>keys.includes(a.key))} onChange={e=>{const rest=keys.filter(k=>!group.some(a=>a.key===k));choose(e.target.checked?[...rest,...group.map(a=>a.key)].slice(0,400):rest)}}/>{t(category)} · {group.length} · {volume(group.reduce((sum,a)=>sum+a.size,0))} {t("· выбрано")} {group.filter(a=>keys.includes(a.key)).length}</summary>{entries}</details>:entries})}
 {busy&&<progress className="loadBar"/>}{!items.length&&<p>{busy?t("Чтение…"):temp?t("Старых временных файлов нет."):t("Копий ClearShelf пока нет.")}</p>}{extra}</article>
 <footer><div>{message||t("Всего файлов:")+" "+items.length}<small>{picked.length>400?t("Выберите не более 400 файлов"):t("Выбрано:")+" "+picked.length+" · "+volume(picked.reduce((n,f)=>n+f.size,0))}</small></div>
 {mode!=="preview"&&<button className="active" disabled={busy||!keys.length||keys.length>400} onClick={()=>recycle()}>{mode==="demo"?t("Имитировать очистку"):t("В корзину")}</button>}</footer></>
}
type Entry={path:string,size:number,files:number}
type DiskNode=Entry&{direct:number,count:number,folders:Entry[],filesHere:{name:string,size:number,modified:string}[]}
type Summary={used:number,root:string,state:string,skipped:number,scanned:number,size:number,old:{name:string,size:number}[]}
type Report=Summary&{links:number,denied:number,scanning?:string,paused:boolean,nodes:DiskNode[],drives:string[],free:number,capacity:number}
function volume(n:number){
 return n<1048576?Math.ceil(n/1024)+" "+t("КБ"):bytes(n/1024)
}
const expanded=new Set<string>()
function Disk({clean,dense,manage}:{clean:()=>void,dense:boolean,manage:boolean}){
 const [info,setInfo]=useState<{name:string,path:string,size:number,files:number,pct:number}>()
 const [selected,select]=useState<string[]>([])
 const [notice,note]=useState("")
 const [sort,order]=useState("size")
 const [reverse,flip]=useState(true)
 const [pending,setPending]=useState<{action:string,paths:string[]}>()
 const [folderName,setFolderName]=useState("")
 const [report,setReport]=useState<Report>()
 const [error,setError]=useState(false)
 const timer=useRef(0),seq=useRef(0)
 async function read(query=""){
  clearTimeout(timer.current)
  const id=++seq.current
  try{
   const next=await request("disk?"+query,undefined,JSON.stringify([...expanded]))
   if(id!==seq.current)return
   setReport(next);setError(false)
   if(next.scanning)timer.current=window.setTimeout(()=>read(),1200)
  }catch{if(id===seq.current)setError(true)}
 }
 useEffect(()=>{read();return ()=>{seq.current++;clearTimeout(timer.current)}},[])
 if(error)return <button onClick={()=>read()}>{t("Повторить чтение")}</button>
 if(!report)return <p>{t("Открываем диск…")}</p>
 const d=report
 const nodes=new Map(d.nodes.map(n=>[n.path,n]))
 const drive="drive="+encodeURIComponent(d.root)
 function toggle(path:string){
  if(expanded.has(path))expanded.delete(path)
  else expanded.add(path)
  read()
 }
 const displayed:string[]=[]
 async function act(action:string,paths:string[],confirmed=false){
  if(!confirmed&&action!=="show"&&action!=="open"){setFolderName("");setPending({action,paths});return}
  setPending(undefined)
  const name=action==="mkdir"?folderName:undefined
  try{
   const result=await request("disk-action?reviewed=1",undefined,JSON.stringify({action,paths,name}))
   note(result)
   if(result==="Папка создана"||result.startsWith("В корзине")||result.startsWith("Операция прервана")){
    select([]);await read()
   }
  }catch(e){note(String(e))}
 }
 function compare(a:Entry,b:Entry){
  const value=sort==="name"?a.path.localeCompare(b.path,"ru",{numeric:true}):sort==="files"?a.files-b.files:a.size-b.size
  return reverse?-value:value
 }
 function row(key:string,name:string,size:number,files:number,parent:number,depth:number,leaf=false){
  const pct=parent?100*size/parent:0
  const group=key.endsWith("|files")
  const bin=key.split("\\").some(part=>["$recycle.bin","recycler"].includes(part.toLowerCase()))
  const editable=!bin&&!group&&manage
  if(editable)displayed.push(key)
  const checked=selected.includes(key)
  const mark=()=>select(checked?selected.filter(p=>p!==key):[...selected,key])
  const folder=group?key.slice(0,-6):key
  const actions:Actions={}
  if(!leaf){
   actions[expanded.has(key)?t("Свернуть"):t("Раскрыть")]=()=>toggle(key)
   actions["Свернуть вложенные"]=()=>{
    for(const child of expanded)if(child.startsWith(folder+"\\")||child===folder+"|files")expanded.delete(child)
    read()
   }
  }
  if(!leaf&&!group)actions["Открыть папку"]=()=>act("open",[key])
  if(!group)actions["Показать в Проводнике"]=()=>act("show",[key])
  actions["Сведения"]=()=>setInfo({name,path:folder,size,files,pct})
  actions["Копировать путь"]=()=>navigator.clipboard.writeText(folder)
  actions["Копировать имя"]=()=>navigator.clipboard.writeText(name)
  actions["Копировать размер"]=()=>navigator.clipboard.writeText(volume(size))
  actions["Копировать строку"]=()=>navigator.clipboard.writeText([folder,volume(size),files,pct.toFixed(1)+"%"].join("\t"))
  if(editable){
   actions[checked?t("Снять отметку"):t("Отметить")]=mark
   if(!leaf)actions["Создать папку"]=()=>act("mkdir",[key])
   actions[checked&&selected.length>1?t("В корзину (")+selected.length+")":t("В корзину")]=()=>act("trash",checked?selected:[key])
  }
  if(selected.length)actions["Снять все отметки"]=()=>select([])
  return <div key={key} data-level={leaf?"file":depth===0?"root":depth%2?"child":"deep"} className={"diskLine"+(checked?" marked":"")} onContextMenu={e=>context(e,actions)}>
  {editable&&<input type="checkbox" aria-label={name} checked={checked} onChange={mark}/>}  <button className={leaf?"leaf":"branch"} title={key} disabled={leaf} aria-expanded={leaf?undefined:expanded.has(key)} onClick={()=>toggle(key)}>
   <span className={depth?"nested":""} style={{paddingLeft:depth*18+6}}>{leaf?"· ":expanded.has(key)?"▾ ":"▸ "}{name}</span>
   <strong>{volume(size)}</strong><span>{files.toLocaleString(document.documentElement.lang)}</span>
   <span title={t("Доля в родительской папке ·")+" "+pct.toFixed(2)+"%"} className="ratio"><progress value={pct} max={100}/>{pct.toFixed(1)}%</span></button></div>
 }
 function children(n:DiskNode,depth:number):React.ReactNode{
  const key=n.path+"|files"
  return <>
   {n.count>0&&row(key,t("Файлы в папке"),n.direct,n.count,n.size,depth)}
   {expanded.has(key)&&[...n.filesHere].sort((a,b)=>compare({path:a.name,size:a.size,files:1},{path:b.name,size:b.size,files:1})).map(f=>row(n.path+"\\"+f.name,f.name,f.size,1,n.direct,depth+1,true))}
   {[...n.folders].sort(compare).map(f=><div key={f.path}>{row(f.path,f.path.split("\\").pop()!,f.size,f.files,n.size,depth)}
   {expanded.has(f.path)&&nodes.has(f.path)&&children(nodes.get(f.path)!,depth+1)}</div>)}
  </>
 }
 return <>
 {info&&<Modal title={info.name} cancel={()=>setInfo(undefined)} label={t("Скопировать путь")} accept={()=>{navigator.clipboard.writeText(info.path);setInfo(undefined)}}>
  <p>{info.path}</p><p>{volume(info.size)} · {info.files.toLocaleString(document.documentElement.lang)} {t("файлов ·")} {info.pct.toFixed(1)}{t("% в родительской папке")}</p>
 </Modal>}
 {pending&&<Modal title={pending.action==="mkdir"?t("Создать папку"):t("Переместить в корзину с содержимым?")}
  label={pending.action==="mkdir"?t("Создать"):t("В корзину")} disabled={pending.action==="mkdir"&&!folderName.trim()}
  cancel={()=>setPending(undefined)} accept={()=>act(pending.action,pending.paths,true)}>
  <div className="paths">{pending.paths.map(p=><p key={p}>{p}</p>)}</div>
  {pending.action==="mkdir"&&<input autoFocus placeholder={t("Название папки")} value={folderName} onChange={e=>setFolderName(e.target.value)}/>}
 </Modal>}
 <div className="platforms">{d.drives.map(root=><button key={root} className={root===d.root?"active":""} onClick={()=>{select([]);note("");read("drive="+encodeURIComponent(root))}}>{root}</button>)}
 {(d.scanning||d.paused)&&<button onClick={()=>read(d.paused?drive:"stop=1")}>{d.paused?t("Продолжить"):t("Пауза")}</button>}
 <button onClick={()=>read(drive+"&reset=1")}>{t("Пересчитать")}</button><button onClick={()=>{expanded.clear();read()}}>{t("Свернуть всё")}</button><button onClick={clean}>{t("Полная очистка")}</button></div>
 <div className="diskMeta">{d.root} · {t(d.state)} · {d.scanned.toLocaleString(document.documentElement.lang)} {t("файлов ·")} {volume(d.nodes[0].size)} {t("· пропущено")} {d.skipped} {t("(ссылки")} {d.links}{t(", нет доступа")} {d.denied}{t(", ошибки чтения")} {d.skipped-d.links-d.denied})</div>
 <BinTools refresh={notice} tell={note}/>
 <article className={dense?"fileTree dense":"fileTree"}>
 {(()=>{const body=children(d.nodes[0],0)
 return <><div className="treeHead tableTitle"><input type="checkbox" aria-label={t("Выбрать все видимые")} checked={!!displayed.length&&displayed.every(p=>selected.includes(p))} onChange={e=>select(e.target.checked?displayed:[])}/>
 {["name","size","files","share"].map((id,i)=><SortLabel key={id} label={[t("Папка или файл"),t("Размер"),t("Файлы"),t("Доля в папке")][i]} active={sort===id} descending={reverse} click={()=>{flip(sort===id?!reverse:id!=="name");order(id)}}/>)}</div>{body}</>})()}</article>
 <footer>{notice||d.root} {selected.length>0&&<button disabled={selected.length>400} onClick={()=>act("trash",selected)}>{t("В корзину (")}{selected.length})</button>} {t("· свободно")} {volume(d.free)} {t("из")} {volume(d.capacity)}</footer></>
}
function ScanStatus(){
 const [reports,set]=useState<Summary[]>([])
 useEffect(()=>{
  let live=true
  let timer=0
  async function poll(){
   try{
    const rows=await request("disk-progress")
    if(live && Array.isArray(rows))set(rows)
   }catch{}
   if(live)timer=window.setTimeout(poll,1600)
  }
  poll()
  return ()=>{live=false;clearTimeout(timer)}
 },[])
 const current=reports.find(r=>r.state==="Сканирование")??reports.find(r=>r.state==="Пауза")
 if(!current)return null
 const pct=current.used?Math.min(99,Math.floor(current.size*100/current.used)):0
 return <div className="scanStatus" role="status" title={t("Оценка по сумме размеров файлов относительно занятого места. Сжатие, ссылки и права доступа влияют на точность.")}>
 <b>{t(current.state)} {current.root}</b><progress max={100} value={current.used?pct:undefined}/>
 <span>{current.used?"≈ "+pct+"% · ":""}{volume(current.size)} · {current.scanned.toLocaleString(document.documentElement.lang)} {t("файлов")}</span></div>
}
function BinTools({refresh,tell,cleanup=false}:{refresh:string,tell:(s:string)=>void,cleanup?:boolean}){
 const [bin,set]=useState<{ok:boolean,count:number,size:number,admin:boolean,canEmpty:boolean}>()
 const [emptying,lock]=useState(false)
 async function empty(){
  lock(true)
  try{
   const result=await request("bin-empty")
   if(result==="failed")throw Error()
   if(result==="done"){set(await request("bin-info"));tell(t("Корзина очищена"))}
  }catch{tell(t("Не удалось очистить корзину"))}
  finally{lock(false)}
 }
 useEffect(()=>{
  let live=true
  const read=()=>request("bin-info").then(b=>{if(live)set(b)}).catch(()=>{})
  read()
  const timer=setInterval(read,5000)
  return ()=>{live=false;clearInterval(timer)}
 },[refresh])
 async function open(path:string){
  try{if(!await request(path))tell(t("Открытие отменено или недоступно в демо"))}catch{tell(t("Не удалось открыть окно"))}
 }
 return <div className="binTools"><button onClick={()=>open("bin-open")}>{t("Открыть корзину ↗")} {bin?.ok&&" · "+bin.count+" "+t("шт. ·")+" "+volume(bin.size)}</button>
 {cleanup&&bin?.canEmpty&&<button disabled={emptying||!bin.ok||!bin.count} onClick={empty}>{t("Очистить корзину")}</button>}
 {!cleanup&&bin?.admin&&<button title={t("Новый анализ в отдельном окне без удаления")} onClick={()=>open("admin-view")}>{t("Анализ от администратора ↗")}</button>}</div>
}
type Candidate={key:string,file:string,size:number}
function SectionRow({title,description,end,click,disabled=false}:{title:string,description:string,end:string,click:()=>void,disabled?:boolean}){
 return <button className="sectionRow" disabled={disabled} onClick={click}><span><b>{title}</b><small>{description}</small></span><strong>{end}　›</strong></button>
}
function SelectBox({count,total,change}:{count:number,total:number,change:(on:boolean)=>void}){
 return <input type="checkbox" aria-label={t("Выбрать все")} disabled={!total} ref={el=>{if(el)el.indeterminate=count>0&&count<total}} checked={!!total&&count===total} onChange={e=>change(e.target.checked)}/>
}
const sumFiles=(files:Candidate[])=>volume(files.reduce((n,f)=>n+f.size,0))
function FileReview({name,files,large,mode,close,done}:{name:string,files:Candidate[],large:boolean,mode:Data["mode"],close:()=>void,done:(s:string)=>void}){
 const [keys,choose]=useState<string[]>([]),[asking,ask]=useState(false),[busy,lock]=useState(false)
 const [sort,order]=useState(1),[query,search]=useState("")
 const visible=files.filter(f=>f.file.toLowerCase().includes(query.toLowerCase())).sort((a,b)=>Math.sign(sort)*(Math.abs(sort)===1?b.size-a.size:a.file.localeCompare(b.file)))
 const picked=files.filter(f=>keys.includes(f.key))
 async function clean(){
  ask(false);lock(true)
  try{
   const result=await request(large?"disk-action?reviewed=1":"full-trash?reviewed=1",undefined,JSON.stringify(large?{action:"trash",paths:keys}:keys))
   done(mode==="demo"?t("Имитация очистки завершена"):large?result:t("В корзину перенесено ·")+" "+result)
  }catch{done(t("Не удалось завершить очистку. Проверьте список."))}
 }
 if(asking)return <Modal title={t("Перенести выбранное в корзину?")} label={mode==="demo"?t("Имитировать"):t("В корзину")} cancel={()=>ask(false)} accept={clean}><p>{name} · {keys.length} {t("шт. ·")} {sumFiles(picked)}</p>{large&&<p>{t("Проверьте выбор. Дата изменения не показывает, когда файл использовали.")}</p>}</Modal>
 return <DialogFrame cancel={()=>{if(!busy)close()}}><h2>{name}</h2>
 <input className="fileSearch" type="search" placeholder={t("Поиск по имени или пути")} value={query} onChange={e=>search(e.target.value)}/>
 <div className="reviewScroll"><table className="reviewTable"><thead><tr><th>{!large&&<SelectBox count={visible.filter(f=>keys.includes(f.key)).length} total={visible.length} change={on=>choose(on?visible.slice(0,400).map(f=>f.key):[])}/>}</th>
 <th><button onClick={()=>order(sort===2?-2:2)}>{t("Файл")} {sort===2?"↑":sort===-2?"↓":"↕"}</button></th><th><button onClick={()=>order(sort===1?-1:1)}>{t("Размер")} {sort===1?"↓":sort===-1?"↑":"↕"}</button></th></tr></thead>
 <tbody>{visible.map(f=>{const i=f.file.lastIndexOf("\\")+1;return <tr key={f.key} className={keys.includes(f.key)?"picked":""}><td><input aria-label={f.file} type="checkbox" checked={keys.includes(f.key)} disabled={busy||keys.length>=400&&!keys.includes(f.key)} onChange={e=>choose(e.target.checked?[...keys,f.key]:keys.filter(k=>k!==f.key))}/></td><td><b>{f.file.slice(i)}</b><small>{f.file.slice(0,i)}</small></td><td>{volume(f.size)}</td></tr>})}</tbody></table>
 {!visible.length&&<p>{t("Ничего не найдено")}</p>}</div>
 <div className="actionLine"><span>{t("Выбрано")} {keys.length} {t("из")} {files.length} · {sumFiles(picked)}</span>
 <button disabled={busy} className="reviewClose" onClick={close}>{t("Закрыть")}</button><button className="active" disabled={!keys.length||mode==="preview"||busy} onClick={()=>ask(true)}>{busy?t("Очистка…"):t("Очистить выбранные")}</button></div></DialogFrame>
}
function Review({mode,records,registry}:{mode:Data["mode"],records:number,registry:()=>void}){
 const [reports,set]=useState<Summary[]>([]),[items,update]=useState<Backup[]>([])
 const [busy,lock]=useState(false),[message,tell]=useState("")
 const [group,show]=useState<{name:string,files:Candidate[],large:boolean}>()
 async function scan(){
  lock(true)
  try{update(await request("full-temporary"));set(await request("disk-summary"))}catch{tell(t("Не удалось обновить результаты"))}
  finally{lock(false)}
 }
 useEffect(()=>{
  let live=true
  scan()
  const timer=setInterval(async()=>{try{const data=await request("disk-summary");if(live)set(data)}catch{}},2200)
  return ()=>{live=false;clearInterval(timer)}
 },[])
 const large=reports.flatMap(d=>d.old.map(f=>({key:f.name,file:f.name,size:f.size})))
 function row(name:string,files:Candidate[],large=false){
  return <SectionRow key={name} title={t(name)} description={large?t("От 500 МБ, без изменений 180 дней · только ручной выбор"):files.length+" "+t("шт. · старше 7 дней")} end={files.length?sumFiles(files):t("Нет файлов")} disabled={busy||!files.length} click={()=>show({name,files,large})}/>
 }
 return <article className="fullPanel">
 <div className="actionLine"><h2>{t("Файлы и кэш ·")} {sumFiles(items)}</h2><button className="reviewRefresh" disabled={busy} onClick={scan}>{t("Обновить")}</button></div>
 {busy&&<progress/>}<p role="status">{message}</p>
 {Array.from(new Set(items.map(f=>f.category))).map(c=>row(c,items.filter(f=>f.category===c)))}
 {!busy&&!items.length&&<p>{t("Временных файлов старше недели не найдено")}</p>}
 <BinTools refresh={message} tell={tell} cleanup/>
 <h2>{t("Проверить вручную")}</h2>
 <SectionRow title={t("Остатки программ")} description={t("Записи Windows и найденные папки")} end={String(records)} click={registry}/>
 {row(t("Крупные старые файлы"),large,true)}
 {reports.map(d=><div className="scanNote" key={d.root}>{d.root} · {t(d.state)} · {d.scanned.toLocaleString(document.documentElement.lang)} {t("файлов")} {d.state==="Сканирование"&&<progress max={d.used||1} value={Math.min(d.size,d.used)}/>}</div>)}
 {group&&<FileReview {...group} mode={mode} close={()=>show(undefined)} done={s=>{show(undefined);tell(s);scan()}}/>}
 </article>
}
function SettingsCard({title,children}:{title?:string,children:React.ReactNode}){
 return <div className="settingsCard">{title&&<h2>{title}</h2>}{children}</div>
}

const full="http://127.0.0.1:48763/"
const repo="https://github.com/SkobelkinZakhar/ClearShelf"
const release=repo+"/releases/latest/download/"
function useRelease(helper:string|undefined,displayVersion:string|undefined,snooze:string,postpone:(value:string)=>void){
 const current=helper||buildVersion
 const [info,setInfo]=useState<Awaited<ReturnType<typeof latestRelease>>>()
 const [busy,checking]=useState(false),[failed,fail]=useState(false)
 const [open,show]=useState(false),[hidden,hide]=useState(false)
 const active=useRef<AbortController|null>(null)
 async function check(manual:boolean){
  if(active.current)return
  const controller=active.current=new AbortController()
  const timer=setTimeout(()=>controller.abort(),9000)
  checking(true);fail(false)
  try{
   const result=await latestRelease(controller.signal)
   if(active.current!==controller)return
   setInfo(result)
   if(manual)show(true)
  }catch{if(manual&&active.current===controller)fail(true)}
  finally{
   clearTimeout(timer)
   if(active.current===controller){active.current=null;checking(false)}
  }
 }
 useEffect(()=>{
  check(false)
  return ()=>{active.current?.abort();active.current=null}
 },[])
 const newer=info?.newerThan(current)
 const critical=newer&&info.level==="critical"
 const important=newer&&info.level==="important"
 const notice=info&&notification(info,current,snooze)
 const close=()=>{show(false);if(critical)hide(true)}
 const title=critical?t("Критическое обновление"):important?t("Важное обновление"):newer?t("Доступно обновление"):t("Обновлений нет")
 const versions=<p>{web&&!helper?t("Версия сайта"):t("Текущая версия")} · {displayVersion||current}
  {info&&(open||notice)&&<>　{t("Последний релиз")} · {info.tag}</>}</p>
 return {
  settings:<section className="selfUpdate"><div><h2>ClearShelf</h2>{versions}
   <small>{t("При запуске проверяем важные и критические обновления на GitHub. Загрузка только вручную.")}</small></div>
   <button disabled={busy} onClick={()=>check(true)}>{busy?"…":t("Проверить обновления")}</button>
   {failed&&<p role="alert">{t("Не удалось проверить обновления. Повторите позже.")}</p>}</section>,
  notice:<>
   {notice==="important"&&!hidden&&!open&&<div className="scan releaseNotice" role="status">
    <b>{title} · {info.tag}</b><button onClick={()=>show(true)}>{t("Что нового")}</button>
    <button onClick={()=>{postpone(info.tag+":"+(Date.now()+86400000))}}>{t("Отложить на сутки")}</button></div>}
   {info&&(open||notice==="critical"&&!hidden)&&<DialogFrame cancel={close}>
    <h2 className={critical?"criticalRelease":""}>{critical&&"⚠ "}{title} · ClearShelf</h2>
    {versions}
    {critical&&<p role="alert" className="caution">{t("Обновите ClearShelf как можно скорее из-за риска для безопасности или совместимости.")}</p>}
    <h3>{t("Что нового")}</h3>
    <div className="releaseNotes" tabIndex={0}>{info.notes||t("Описание доступно на GitHub.")}</div>
    <div className="controls"><button onClick={close}>{t("Закрыть")}</button>
     <a href={repo+"/releases/tag/"+info.tag} target="_blank" rel="noopener noreferrer">{t("Открыть релиз на GitHub")} ↗</a></div>
   </DialogFrame>}
  </>
 }
}
function ProjectLinks(){
 return <section className="projectLinks">
  <h2>{t("О проекте")} · ClearShelf</h2>
  <div>{[["☆",t("Поддержать проект на GitHub"),""],["",t("Сообщить об ошибке"),"/issues/new?template=bug.md"],["",t("Предложить улучшение"),"/issues/new?template=idea.md"]].map(([icon,label,path])=>
    <a key={path} href={repo+path} target="_blank" rel="noopener noreferrer">{icon} {t(label)} <span aria-hidden="true">↗</span></a>)}</div>
  <small>{t("Обращения на GitHub видны всем. Логи и данные ПК не прикрепляются.")}</small>
 </section>
}
let access=""
async function webRequest(path:string){
 const [route,query]=path.split("?")
 if(route==="prefs"){
  const prefs={...defaults,...JSON.parse(localStorage.getItem("cs-prefs")||"{}")}
  if(query){new URLSearchParams(query).forEach((v,k)=>{if(Object.hasOwnProperty.call(defaults,k))prefs[k]=(k==="snooze"||k==="theme"||k==="language")?v:v==="true"});localStorage.setItem("cs-prefs",JSON.stringify(prefs))}
  return prefs
 }
 if(route==="list")return {mode:"preview",rows:[],errors:0}
 throw Error(t("Сначала подключите ClearShelf"))
}
function Connection({onChange}:{onChange:()=>void}){
 const [state,set]=useState("checking"),[pending,lock]=useState(false),[error,tell]=useState("")
 const windows=/Win/.test(navigator.platform)
 const download=windows?"ClearShelf.exe":/Mac/.test(navigator.platform)?"ClearShelf-osx-arm64.tar.gz":"ClearShelf-linux-x64.tar.gz"
 const seq=useRef(0)
 const [waiting,wait]=useState(false)
 async function probe(){
  const id=++seq.current
  let next="offline"
  try{
   const session=access
   const r=await fetch(full+(session?"progress":"status"),{method:session?"POST":"GET",headers:session?{Authorization:"Bearer "+session}:{},signal:AbortSignal.timeout(2400),cache:"no-store",credentials:"omit",redirect:"error"})
   const v=r.ok?await r.text():""
   if(session){if(v && Number.isFinite(JSON.parse(v).visited))next="ready"}
   else if(["ClearShelf 0.26","ClearShelf 0.27","ClearShelf 0.30","ClearShelf 0.31"].includes(v))next="ready"
   else if(/^ClearShelf( [0-9.]+)?$/.test(v))next="old"
  }catch{}
  if(id!==seq.current)return
  set(next)
  if(next==="ready"||next==="old"){
   tell(prev=>prev.startsWith(t("Нет ответа."))?"":prev)
   wait(false)
  }
 }
 function launch(){tell("");wait(true)}
 useEffect(()=>{
  probe()
  window.addEventListener("focus",probe)
  const timer=setInterval(probe,waiting?2600:6000)
  const stop=waiting?window.setTimeout(()=>{
   seq.current++
   wait(false);set("offline")
   tell(t("Нет ответа. Запустите EXE вручную. Если он уже открыт, проверьте разрешение на доступ к локальной сети для этого сайта."))
  },6500):undefined
  return ()=>{seq.current++;clearTimeout(stop);clearInterval(timer);window.removeEventListener("focus",probe)}
 },[waiting])
 async function connect(){
  lock(true);tell("")
  try{
   const r=await fetch(full+"connect",{method:"POST",headers:{"X-ClearShelf":"1"},credentials:"omit"})
   if(r.status===409){tell(t("Запрос уже открыт. Проверьте окно ClearShelf на компьютере."));return}
   if(!r.ok)throw Error()
   const key=await r.text()
   if(!/^[A-F0-9]{64}$/.test(key))throw Error()
   access=key
   onChange()
  }catch{tell(t("Подключение отменено. Проверьте окно ClearShelf в Windows."));probe()}finally{lock(false)}
 }
 async function activate(){
  try{const r=await fetch(full+"open",{method:"POST",headers:{"X-ClearShelf":"1"},signal:AbortSignal.timeout(3000)});if(r.status!==204)throw Error();tell(t("Запрос передан. Если окно не появилось, откройте ClearShelf из трея."))}catch{tell(t("Запустите ClearShelf заново"))}
 }
 if(access)return <div className={"connected "+state}><span role="status">{state==="ready"?t("●　Компьютер подключён"):state==="checking"?t("Проверяем связь…"):t("Нет ответа от ClearShelf")}</span>{error&&<small>{error}</small>}<button disabled={state!=="ready"} onClick={activate}>{t("Открыть в Windows ↗")}</button><button onClick={async()=>{try{if(state==="ready")await request("disconnect")}catch{}finally{location.replace(location.pathname)}}}>{state==="offline"?t("Подключиться заново"):t("Отключить")}</button></div>
 const refreshed=performance.getEntriesByType("navigation").some(e=>(e as PerformanceNavigationTiming).type==="reload")
 const ready=state==="ready", checking=state==="checking"||waiting, old=state==="old"
 return <div className="connectCard">
 <img src="./logo.svg" width="48" height="48" alt=""/>
 <h2 role="status">{pending?t("Подтвердите доступ на ПК"):waiting?t("Ждём ответа приложения…"):checking?t("Ищем ClearShelf…"):ready?t("ClearShelf на связи"):old?t("Обновите ClearShelf"):windows?t("Подключите ClearShelf"):t("ClearShelf для Windows")}</h2>
 <p>{pending?t("Проверьте запрос в окне ClearShelf поверх других окон."):checking?waiting?t("Если браузер не предложил открыть приложение, скачайте EXE и запустите его один раз."):t("Проверяем соединение с этим компьютером."):ready&&refreshed?t("После обновления вкладки подтвердите доступ ещё раз. Запускать EXE заново не нужно."):ready?t("Разрешите доступ к программам, дискам и истории на 15 минут. Удаление подтверждается отдельно в Windows."):old?t("Запустите новую версию, чтобы продолжить."):windows?t("Сначала скачайте и откройте EXE. При первом запуске ClearShelf настроит кнопку для следующих посещений."):t("В браузере можно проверить размер папки без установки. Управление программами доступно в Windows.")}</p>
 {waiting&&<div><a className="launch" href={release+download}>{t("Скачать ClearShelf.exe")}</a><button onClick={()=>{wait(false);set("offline");tell("")}}>{t("Отмена")}</button></div>}
 {checking||pending?<progress aria-label={t("Подключение")}/>:<div>
 {ready?<button className="active" onClick={connect}>{refreshed?t("Подключиться снова"):t("Подключить")}</button>:<>
 {windows&&!old&&!error&&<a className="secondary" href="clearshelf://open" onClick={launch}>{t("Запустить в трее")}</a>}
 <a className="launch" href={release+download}>{windows?t("Скачать EXE без установки"):t("Скачать ClearShelf")}</a>
 {error&&windows&&!old&&<a className="secondary" href="clearshelf://open" onClick={launch}>{t("Повторить запуск")}</a>}</>}
 </div>}
 {error&&!pending&&<p role="alert">{error}</p>}
 {!ready&&!checking&&<details><summary>{t("Как подключиться и проверить файл")}</summary>
 <p>{t("Откройте скачанный EXE. Версия 0.31 настраивает запуск автоматически. Если вы его отключили, включите «Разрешить запуск с сайта» в настройках. Разрешите браузеру доступ к локальной сети и вернитесь на эту вкладку.")}</p>
 <p>{t("Если нет .NET Desktop и ASP.NET Core 8 x64, используйте")} <a href={release+"ClearShelf-Setup.exe"}>{t("установщик для Windows")}</a>.</p>
 <p>{t("Сборки Windows пока без цифровой подписи. Сверьте SHA-256 с SHA256SUMS.txt в релизе.")} <a href="https://github.com/SkobelkinZakhar/ClearShelf/blob/main/README.ru.md">{t("Исходный код и лицензии ↗")}</a></p></details>}
 {!ready&&!checking&&<div className="connectionLinks"><button onClick={probe}>{t("Проверить связь")}</button><a href="https://github.com/SkobelkinZakhar/ClearShelf/releases/latest">{t("Все версии ↗")}</a></div>}
 </div>
}
function Portable(){
 const [options,set]=useState({web:false,shortcut:false,tray:false})
 const [open,show]=useState(false),[busy,lock]=useState(false),[error,tell]=useState("")
 const [first,initial]=useState(false),[moved,repair]=useState(false)
 async function update(action:"check"|"edit"|"save"|"skip"){
  if(busy)return
  lock(true);tell("")
  try{
   const r=await request(action==="skip"?"integration?skip=1":"integration",undefined,action==="save"?JSON.stringify(options):undefined)
   if(r.disabled)return
   if(r.error)throw Error(r.error)
   tell(r.warning||"");set(r.options);initial(r.first);repair(r.moved)
   show(action==="edit"||action==="check"&&r.first)
  }catch(e){tell(String(e));show(action!=="check"&&action!=="skip")}finally{lock(false)}
 }
 useEffect(()=>{
  update("check")
  const edit=()=>update("edit")
  window.addEventListener("portable",edit)
  return ()=>window.removeEventListener("portable",edit)
 },[])
 if(!open)return null
 const cancel=()=>{if(!busy){if(first&&!moved)update("skip");else show(false)}}
 return <DialogFrame cancel={cancel}><h2>{moved?t("Обновить ссылки на ClearShelf?"):t("Настройте ClearShelf")}</h2>
 <p>{moved?t("Путь к приложению изменился. Сохраните настройки, чтобы обновить ссылки."):t("Запуск с сайта настраивается автоматически. Доступ к данным всегда нужно подтверждать на ПК.")}</p>
 <div className="portableChoices">{([
  ["web",t("Разрешить запуск с сайта"),t("Добавить в Windows ссылку clearshelf://. Доступ к данным подтверждается отдельно.")],
  ["shortcut",t("Создать ярлык на рабочем столе"),t("Ярлык будет открывать этот EXE. Сначала сохраните его в постоянной папке.")],
  ["tray",t("Сворачивать в трей"),t("При сворачивании окно скроется. Двойной щелчок по значку вернёт его.")]
 ] as const).map(([key,title,hint])=><label key={key}><input disabled={busy} type="checkbox" checked={options[key]} onChange={e=>set({...options,[key]:e.target.checked})}/><span><b>{title}</b><small>{hint}</small></span></label>)}</div>
 {error&&<p role="alert">{error}</p>}
 <div className="actionLine"><button disabled={busy} onClick={cancel}>{first?t("Оставить как есть"):t("Отмена")}</button><button disabled={busy} className="active" onClick={()=>update("save")}>{t("Сохранить")}</button></div></DialogFrame>
}
function Root(){
 const [epoch,change]=useState(0)
 return <App key={epoch} connected={()=>change(v=>v+1)}/>
}
function App({connected}:{connected:()=>void}){
 useEffect(()=>{if(!web||!access)return;const id=setTimeout(()=>location.reload(),900000);return ()=>clearTimeout(id)},[])
 const [offline,setOffline]=useState(web||token?"":t("Откройте ClearShelf через Browser.exe."))
 useEffect(()=>{const stop=()=>setOffline(lost);window.addEventListener("disconnected",stop);return ()=>window.removeEventListener("disconnected",stop)},[])
 const [prefs,apply]=useState(defaults)
 selectLanguage(prefs.language||"en")
 const [skip,remember]=useState(false)
 const [saving,savingNow]=useState(false)

 async function save(next:typeof defaults){
  savingNow(true)
  try{
   apply(await request("prefs?theme="+next.theme+"&confirm="+next.confirm+"&compact="+next.compact+"&measure="+next.measure+"&icons="+next.icons+"&approximate="+next.approximate+"&denseDisk="+next.denseDisk+"&language="+next.language+"&snooze="+encodeURIComponent(next.snooze||"")))
   fail("")
   return true
  }catch{fail(t("Не удалось сохранить настройки."));return false}
  finally{savingNow(false)}
 }
 useEffect(()=>{
  let live=true
  function sync(){if(web||token)request("prefs").then(p=>{if(live)apply(p)}).catch(()=>{})}
  sync();window.addEventListener("focus",sync)
  return ()=>{live=false;window.removeEventListener("focus",sync)}
 },[])
 useEffect(()=>{
  const media=matchMedia("(prefers-color-scheme: dark)")
  function update(){document.documentElement.dataset.theme=prefs.theme==="system"?(media.matches?"dark":"light"):prefs.theme}
  update();media.addEventListener("change",update)
  return ()=>media.removeEventListener("change",update)
 },[prefs.theme])
 const [data,set]=useState<Data>({mode:"preview",rows:[],errors:0})
 const [tab,filter]=useState(0),[query,search]=useState(""),[page,show]=useState(0)
 const [sort,order]=useState("name"),[selected,select]=useState<string[]>([])
 const [busy,wait]=useState(false),[error,fail]=useState(""),[log,record]=useState<string[]>([])
 const [review,confirm]=useState(false),[detail,inspect]=useState<Row>()
 const [scan,scanning]=useState(false),[count,progress]=useState({visited:0,found:0,stage:t("Чтение реестра"),checkedFiles:0})
 const [icons,paint]=useState<Record<string,string|null>>({})
 const [active,operation]=useState("")
 useEffect(()=>{
  if(!scan)return
  let live=true
  const timer=setInterval(()=>request("progress").then(p=>{if(live)progress(p)}).catch(()=>{}),350)
  return ()=>{live=false;clearInterval(timer)}
 },[scan])
 useEffect(()=>{
  let live=true
  const pending=prefs.icons?data.rows.map(a=>a.key):[]
  async function load(){
   while(live&&!lost&&pending.length){
    const keys=pending.splice(0,10)
    try{
     const batch=await request("icons?keys="+keys.join(","))
     if(live)paint(prev=>({...prev,...Object.fromEntries(keys.map(k=>[k,batch[k]||null]))}))
    }catch{if(live)paint(prev=>({...prev,...Object.fromEntries(keys.map(k=>[k,null]))}))}
   }
  }
  load();load()
  return ()=>{live=false}
 },[data,prefs.icons])
 async function reload(){
  scanning(true);progress({visited:0,found:0,stage:t("Чтение реестра"),checkedFiles:0})
  wait(true);fail("");select([]);inspect(undefined)
  try{const next=await request("list");paint({});updateSizes({});set(next);return next as Data}catch(e){fail(String(e))}finally{wait(false);scanning(false)}
 }
 useEffect(()=>{if(token||access)reload()},[])
 const selfUpdate=useRelease(data.appVersion,data.displayVersion,prefs.snooze||"",snooze=>save({...prefs,snooze}))
 const {mode}=data
 const [sizes,updateSizes]=useState<Record<string,number|null>>({})
 useEffect(()=>{
  const controller=new AbortController()
  const pending=data.rows.filter(a=>prefs.measure&&a.measure)
  async function measure(){
   while(!lost&&pending.length&&!controller.signal.aborted){
    const row=pending.shift()!
    try{
     const result=await request("measure?key="+row.key,controller.signal)
     if(!controller.signal.aborted)updateSizes(old=>({...old,[row.key]:result.bytes}))
    }catch{if(!controller.signal.aborted)updateSizes(old=>({...old,[row.key]:null}))}
   }
  }
  measure();measure()
  return ()=>controller.abort()
 },[data,prefs.measure])
 const rows=data.rows.map(a=>!a.date&&prefs.approximate&&a.folderDate?{...a,date:a.folderDate}:a).map(a=>prefs.measure&&sizes[a.key]!=null?{...a,kb:sizes[a.key]!/1024,measured:true}:a)
 const remaining=rows.filter(a=>prefs.measure&&a.measure&&!(a.key in sizes)).length
 const [descending,direction]=useState(false)
 function sortBy(field:string){direction(sort===field?!descending:field==="size"||field==="date");order(field)}
 const chosen=rows.filter(a=>selected.includes(a.key))
 const [automatic,auto]=useState(true)
 const [post,setPost]=useState<Row[]>([])
 const [limit,threshold]=useState(1024)
 const [info,details]=useState<Info>()
 const [notice,note]=useState("")
 const [last,stamp]=useState("")
 useEffect(()=>{if(data.rows.length)stamp(new Date().toLocaleTimeString("ru",{hour:"2-digit",minute:"2-digit"}))},[data])
 useEffect(()=>{
  let live=true
  details(undefined);note("")
  if(detail)request("details?key="+detail.key).then(i=>{if(live)details(i)}).catch(()=>{if(live)note(t("Обновите список для просмотра сведений."))})
  return ()=>{live=false}
 },[detail])

 function close(){inspect(undefined);confirm(false)}
 useEffect(()=>{
  function key(e:KeyboardEvent){if(e.key==="Escape")close()}
  window.addEventListener("keydown",key);return ()=>window.removeEventListener("keydown",key)
 },[])
 const [smart,setSmart]=useState(false)
 const [temp,setTemp]=useState(true),[category,setCategory]=useState("Все")
 const [archive,setArchive]=useState(false),[past,setPast]=useState<string[]>([])
 useEffect(()=>{
  if(!archive||page!==4||busy)return
  let alive=true
  setPast([t("Чтение…")])
  request("history").then(v=>alive&&setPast(v)).catch(()=>alive&&setPast([t("Журнал недоступен")]))
  return ()=>{alive=false}
 },[archive,page,busy])
 const [platform,source]=useState("Все")
 const store=(a:Row)=>a.kind==="Store"||a.kind==="StoreGame"
 const section=rows.filter(a=>(page===0&&tab===5?store(a):a.group===groups[page]||page===0&&store(a))&&(page!==2||category==="Все"||a.category===category)&&(page!==1||platform==="Все"||a.platform===platform))
 const day=new Date();day.setDate(day.getDate()-29)
 const cutoff=day.toLocaleDateString("sv-SE")
 const cleanup=page===3
 const actionable=(page<=2||cleanup)&&mode!=="preview"
 const can=(a:Row)=>cleanup?!!a.clean:a.available
 const labels=cleanup?[t("Все"),t("Можно очистить"),t("Только просмотр"),t("После удаления")]:[page<2?t("Доступные"):t("Все"),t("Недавние"),t("Крупные"),...(page<2?[t("Недоступно"),t("Все")]:[]),...(page===0?["Microsoft Store"]:[])]
 const visible=section.filter(a=>(a.name+" "+a.publisher).replace(/\s+/g," ").toLowerCase().includes(query.trim().replace(/\s+/g," ").toLowerCase())&&
 (cleanup?[true,!!a.clean,!a.clean,!!a.after]:[page===2||a.available||page===1&&store(a),a.date>=cutoff,a.kb>=limit*1024,!a.available,true,store(a)])[tab])
 .sort((a,b)=>{
   if(sort==="name"&&!descending){const first=Number(b.name.startsWith("000 ClearShelf Test "))-Number(a.name.startsWith("000 ClearShelf Test "));if(first)return first}
   const compare=sort==="size"?a.kb-b.kb:sort==="version"?a.version.localeCompare(b.version,"ru",{numeric:true}):
      sort==="date"?a.date.localeCompare(b.date):a.name.localeCompare(b.name,document.documentElement.lang,{numeric:true})
   return (descending?-1:1)*compare
 })
 const matches=visible.filter(a=>can(a))
 function reviewItems(items:Row[]){
   inspect(undefined)
   select(items.map(a=>a.key))
   remember(false)
   if(cleanup?mode==="demo":prefs.confirm||items.some(a=>store(a)||a.reviewCommand||a.everyone||a.force||a.group==="system"))confirm(true)
   else run(items)
 }
 const list=useRef<HTMLElement>(null)
 const back=useRef<{page:number,tab:number,query:string,sort:string,descending:boolean,limit:number,top:number,anchor?:string,offset:number}|undefined>(undefined)
 const restoring=useRef(false)
 function capture(){
  const el=list.current
  if(!el||page>3)return
  const y=el.getBoundingClientRect().top+(el.firstElementChild?.clientHeight||0)
  const anchor=Array.from(el.querySelectorAll<HTMLElement>("[data-key]")).find(r=>r.getBoundingClientRect().bottom>y&&!selected.includes(r.dataset.key!))
  back.current={page,tab,query,sort,descending,limit,top:el.scrollTop,anchor:anchor?.dataset.key,offset:anchor?anchor.getBoundingClientRect().top-y:0}
 }
 function go(i:number){
  if(i===3){setSmart(false);setTemp(true)}
  if(i===4&&!busy)capture()
  restoring.current=false
  show(i);search("");filter(0);select([]);close()
 }
 function resume(){
  const b=back.current
  if(!b){go(0);return}
  restoring.current=true
  show(b.page);filter(b.tab);search(b.query);order(b.sort);direction(b.descending);threshold(b.limit);select([]);close()
 }
 useLayoutEffect(()=>{
  const el=list.current,b=back.current
  if(!el||!b||!restoring.current)return
  const anchor=el.querySelector<HTMLElement>('[data-key="'+b.anchor+'"]')
  el.scrollTop=anchor?el.scrollTop+anchor.getBoundingClientRect().top-el.getBoundingClientRect().top-(el.firstElementChild?.clientHeight||0)-b.offset:b.top
  if(!remaining)restoring.current=false
 },[page,remaining])
 async function cleanBatch(items:Row[]){
   if(items.length>400)throw Error(t("Выберите не более 400 записей за один раз."))
   operation(t("Очистка ·")+" "+items.length)
   const results:string[]=await request("clean",undefined,JSON.stringify(items.map(a=>a.key)))
   record(prev=>[...items.map((a,i)=>new Date().toLocaleTimeString("ru")+"   "+a.name+" · "+t(results[i])),...prev])
 }
 function ask(a:Row){reviewItems([a])}
 async function run(items:Row[],reviewed=false){
  capture();confirm(false);wait(true);fail("")
  try{
   if(cleanup)await cleanBatch(items)
   else for(const a of items){
    operation(a.name)
    const result=await request("run?key="+a.key+"&reviewed="+Number(reviewed))
    record(prev=>[new Date().toLocaleTimeString("ru")+"   "+a.name+" · "+result,...prev])
    if(result==="Пропущено"||result==="Отменено")break
   }
   setArchive(false);show(4);select([]);operation("")
   let refreshed=await reload()
   if(!cleanup&&refreshed){
    const stale=refreshed.rows.filter(a=>a.after&&a.clean&&items.some(p=>p.key===a.key))
    if(automatic&&stale.length){
     wait(true);await cleanBatch(stale)
     refreshed=await reload()??refreshed
    }
    const remains=refreshed.rows.filter(a=>a.after&&a.group==="leftovers"&&items.some(p=>p.name===a.name))
    if(remains.length)setPost(remains)
   }
  }catch(e){fail(String(e))}finally{operation("");wait(false)}
 }
 if(!web&&!token)return <main><h1>ClearShelf</h1>{t("Откройте приложение и выберите «В браузере».")}</main>
 const languagePicker=<select aria-label={t("Язык")} className="languagePicker" disabled={saving} value={prefs.language||"en"} onChange={e=>save({...prefs,language:e.target.value})}>{languages.map((code,i)=><option key={code} value={code}>{[t("Автоматически"),"Русский","English","Deutsch","Español","Français","简体中文"][i]}</option>)}</select>
 const pages=pageNames.map(t)
 const subtitle=[t("Установленные приложения без системных компонентов"),t("Игра определяется по записи Windows, команде удаления и папке установки"),t("Удаление общих библиотек может нарушить работу других программ. Защищённые записи заблокированы."),smart?t("Выберите категорию, чтобы проверить файлы перед очисткой"):temp?t("Выбранные файлы будут перенесены в корзину"):t("Перед очисткой записи реестра создаётся копия .reg"),mode==="demo"?t("Журнал демонстрации хранится до закрытия приложения"):t("Последние 500 действий хранятся на этом компьютере"),mode==="demo"?t("Демонстрация · изменения только до закрытия окна"):t("Общие для приложения и браузера на этом компьютере"),t("Копии записей Windows, созданные перед очисткой ClearShelf"),t("Объём папок и файлов")][page]
 const icon=(a:Row)=>prefs.icons&&icons[a.key]?<img width="34" height="34" src={icons[a.key]!} alt=""/>:<i className={"c"+a.name.charCodeAt(0)%5}>{a.name[0]}</i>
 const loaded=Object.keys(icons).length
 if(offline)return <div className="offline"><h1>ClearShelf</h1><h2>{t("Подключение прервано")}</h2><p>{offline}</p><p>{t("Если удаление уже началось, проверьте результат перед повтором. Команды автоматически не повторяются.")}</p><button className="active" onClick={()=>location.reload()}>{t("Подключиться снова")}</button></div>
 return <div className={prefs.compact?"shell compact":"shell"}>
 <Menu/>{!web&&!!token&&<Portable/>}<aside><strong><img width="30" height="30" src="./logo.svg" alt=""/>ClearShelf</strong>
 <h4>{t("Библиотека")}</h4>
 {[0,1,2,3,4,6,7].map(i=><div key={pages[i]}>{i===3&&<h4>{t("Анализ")}</h4>}<button disabled={busy} className={page===i?"active":""} onClick={()=>go(i)}><Glyph n={i===6?7:i}/>{pages[i]}<b>{(!web||access)&&i<5&&<>{i===4?log.length:rows.filter(r=>r.group===groups[i]||i===0&&store(r)).length}</>}</b></button></div>)}
 <div className="toolsBottom">{page!==5&&languagePicker}<button className={page===5?"active":""} disabled={busy} onClick={()=>go(5)} title={t("Настройки")}><span aria-hidden="true">⚙</span> {t("Настройки")}</button></div>
 <div className="bottom"><span>{web&&!access?"○":"●"}</span> {web&&!access?t("Веб-версия"):mode==="demo"?t("Демонстрация"):mode==="manage"?t("Этот компьютер"):t("Только просмотр")}<small>ClearShelf {data.displayVersion||data.appVersion||buildVersion}</small></div></aside>
 <main><header><div><h1>{pages[page]}</h1><small>{t(subtitle)}</small></div>
 {!web&&("chrome" in window&&(window as any).chrome.webview)&&<button onClick={()=>request("browser").then(ok=>{if(!ok)fail(t("Помощник недоступен. Закройте старую копию в трее и запустите ClearShelf снова."))}).catch(e=>fail(String(e)))}>{t("В браузере")} <Glyph n={8}/></button>}</header>
 {selfUpdate.notice}
 {web&&!!access&&<Connection onChange={connected}/>}{(!web||access)&&<ScanStatus/>}
 {scan?<div className="scan" role="status"><progress max={count.found||1} value={count.checkedFiles||undefined}/>{count.stage} · {count.checkedFiles?count.checkedFiles+" "+t("из")+" "+count.found:t("проверено")+" "+count.visited+" "+t("· найдено")+" "+count.found}</div>:
 active?<div className="scan" role="status"><progress/> {t("Ожидание ·")} {active}</div>:null}
 {error&&<p role="alert">{error}</p>}
 {(!web||access)&&page===3&&<div className="platforms">{[t("Быстрая"),t("Полная"),t("Остатки программ")].map((n,i)=><button key={n} disabled={busy} className={(smart?1:temp?0:2)===i?"active":""} onClick={()=>{select([]);filter(0);setSmart(i===1);setTemp(i!==2)}}>{t(n)}</button>)}</div>} {(!web||access)&&page===4&&<nav>{[t("Этот сеанс"),t("Журнал")].map((n,i)=><button key={n} className={archive===!!i?"on":""} onClick={()=>setArchive(!!i)}>{t(n)}</button>)}</nav>}
 {web&&!access&&page!==5?<article className="welcome"><Connection onChange={connected}/>{page===7&&<iframe title={t("Анализ папки")} className="folderApp" src="./files.html"/>}</article>:page===7?<Disk manage={mode!=="preview"} dense={prefs.denseDisk} clean={()=>{go(3);setSmart(true)}}/>:page===3&&smart?<Review mode={mode} records={rows.filter(a=>a.group==="leftovers").length} registry={()=>{setSmart(false);setTemp(false);filter(0)}}/>:page===3&&temp?<Backups temp mode={mode}/>:page===6?<Backups key="copies" mode={mode}/>:page===5?<article className="preferences">
 <div className="settingsGrid">
 <div className="settingsColumn">
 <SettingsCard title={t("Оформление")}>
 <label>{t("Язык")} {languagePicker}</label>
 <div className="themes">{["system","light","dark"].map((theme,i)=><button key={theme} disabled={saving} aria-pressed={prefs.theme===theme} onClick={()=>save({...prefs,theme})}><span className={"swatch "+theme}/>{[t("По системе"),t("Светлая"),t("Тёмная")][i]}{prefs.theme===theme?" ✓":""}</button>)}</div>
 <label><input id="compact" type="checkbox" disabled={saving} checked={prefs.compact} onChange={e=>save({...prefs,compact:e.target.checked})}/>{t("Компактные строки списка")}</label>
 <div className="sampleBox"><div className="sampleCaption"><b>{t("Предпросмотр таблицы")}</b></div>
 <div className="previewTable">{["Aurora Studio","Lumen Photo","Orbit Notes","Pulse Audio"].map((n,i)=><div className="row" key={n}><div><span className="name">{prefs.icons&&<i className={"c"+i}>{n[0]}</i>}<span>{n}<small>{t("Пример · North Labs")}</small></span></span></div><span>{i?"2.0":"4.2"}</span><span>{[t("1,8 ГБ"),t("720 МБ"),t("45 МБ"),t("208 МБ")][i]}</span><span>12.08.2026</span><button disabled className="remove">{t("Удалить")}</button></div>)}</div>
 </div>
 </SettingsCard>
 <SettingsCard title={t("Анализ и список")}>
 {(["icons","measure","approximate","denseDisk"] as const).map((field,i)=><label key={field}><input type="checkbox" disabled={saving} checked={prefs[field]} onChange={e=>save({...prefs,[field]:e.target.checked})}/>{[t("Загружать значки программ"),t("Уточнять размеры папок в фоне"),t("Показывать дату создания папки программы, если дата установки неизвестна (≈)"),t("Компактное дерево диска (24 пикселя вместо 34)")][i]}</label>)}
 </SettingsCard>
 <SettingsCard title={t("Удаление программ")}>
 <label><input id="confirmation" type="checkbox" disabled={saving} checked={prefs.confirm} onChange={e=>save({...prefs,confirm:e.target.checked})}/>{t("Запрашивать подтверждение перед удалением")}</label>
 <p>{t("Если выключить, кнопка «Удалить» сразу запускает деинсталлятор. Для принудительного удаления и команд с /allusers подтверждение останется.")}</p>
 <p>{t("Очистка реестра, запросы Windows и окна самих программ управляются отдельно.")}</p>
 </SettingsCard>
 <SettingsCard> {!web&&mode==="manage"&&<button onClick={()=>window.dispatchEvent(new Event("portable"))}>{t("Запуск с сайта, ярлык и трей")}</button>}
 <button disabled={saving} onClick={()=>save(defaults)}>{t("Вернуть настройки по умолчанию")}</button></SettingsCard>
 </div>
 <div className="settingsColumn">
 <SettingsCard>{selfUpdate.settings}</SettingsCard>
 <SettingsCard><ProjectLinks/></SettingsCard>
 </div>
 </div>
 </article>:page===4?<article className="history">{archive?past.length?past.map((s,i)=><pre key={i} onContextMenu={e=>context(e,{"Копировать":()=>navigator.clipboard.writeText(s)})}>{s}</pre>):<p>{t("Журнал пока пуст.")}</p>:log.length?log.map((s,i)=><pre key={i} onContextMenu={e=>context(e,{"Копировать":()=>navigator.clipboard.writeText(s)})}>{s}</pre>):<p>{t("В этом сеансе действий пока нет.")}</p>}<button disabled={busy} onClick={resume}>{t("Вернуться к")} {[t("программам"),t("играм"),t("компонентам"),t("очистке")][back.current?.page??0]}</button></article>:<>
 {page===2&&<div className="platforms">{["Все","Windows","Зависимости","Драйверы","Другие"].map(n=><button key={n} className={category===n?"active":""} onClick={()=>{setCategory(n);select([]);search("");filter(0)}}>{t(n)}</button>)}</div>}
 {page===1&&<div className="platforms">{["Все","Steam","Battle.net","Epic Games","GOG","Riot Games","Ubisoft Connect","EA","Xbox","Другие"].map(p=><button key={p} className={p===platform?"active":""} onClick={()=>{source(p);select([]);search("");filter(0)}}>{t(p)}</button>)}</div>}
 <nav>{labels.map((n,i)=><button key={i} className={tab===i?"on":""} onClick={()=>{filter(i);select([]);if(i===2&&!cleanup){order("size");direction(true)}}}>{t(n)}</button>)}

 {!cleanup&&tab===1&&<small>{t("За 30 дней")}</small>}</nav>
 {tab===2&&!cleanup&&<div className="range"><b>{t("От")} {bytes(limit*1024)}</b>
 <input type="range" min="0" max="160" value={Math.round(10*Math.log2(limit))} aria-label={t("Минимальный размер")} onChange={e=>{threshold(Math.round(2**(+e.target.value/10)));select([])}}/>
 {[100,500,1024,5120,10240].map(n=><button key={n} className={limit===n?"active":""} onClick={()=>{threshold(n);select([])}}>{bytes(n*1024)}</button>)}</div>}
 {cleanup&&actionable&&<label className="auto"><input type="checkbox" checked={automatic} onChange={e=>auto(e.target.checked)}/>{t("После удаления очищать подтверждённые устаревшие записи с резервной копией")}</label>}
 <section><label><Glyph n={6}/><input type="search" placeholder={t("Название или издатель")} value={query} onChange={e=>{search(e.target.value);select([])}}/></label>
 {cleanup&&actionable&&<button disabled={busy||!matches.length} onClick={()=>select(matches.every(a=>selected.includes(a.key))?[]:matches.map(a=>a.key))}>{matches.length&&matches.every(a=>selected.includes(a.key))?t("Снять отметки"):t("Автовыбор (")+matches.length+")"}</button>}
 <button disabled={busy} onClick={()=>reload()}><Glyph n={5}/>{t("Обновить")}</button></section>
 <article ref={list} onWheel={()=>restoring.current=false} onPointerDown={()=>restoring.current=false} onTouchStart={()=>restoring.current=false} key={page+"-"+tab+"-"+query}><div className="row head tableTitle">{["name","version","size","date"].map((field,i)=><span key={field}>{i===0&&actionable&&<input type="checkbox" aria-label={t("Выбрать все доступные")} disabled={busy||!matches.length} checked={matches.length>0&&matches.every(a=>selected.includes(a.key))} onChange={e=>select(e.target.checked?matches.map(a=>a.key):[])}/>}<SortLabel label={[t("Название"),t("Версия"),t("Размер"),t("Установка")][i]} active={sort===field} descending={descending} click={()=>sortBy(field)}/></span>)}<span>{t("Действие")}</span></div>
 {visible.map(a=><div key={a.key} data-key={a.key} onContextMenu={e=>{if(!busy)context(e,{"Сведения":()=>inspect(a),"Копировать название":()=>navigator.clipboard.writeText(a.name),...(actionable&&can(a)?{"Выбрать":()=>select([a.key]),"Проверить и удалить":()=>{select([a.key]);confirm(true)}}:{})})}} className={"row "+(selected.includes(a.key)?"chosen":"")}>
 <div>{actionable&&<input type="checkbox" aria-label={a.name} disabled={busy||!can(a)} checked={selected.includes(a.key)} onChange={e=>select(e.target.checked?[...selected,a.key]:selected.filter(k=>k!==a.key))}/>}
 <button className="name" disabled={busy} onClick={()=>inspect(a)}>{icon(a)}<span title={a.name}>{a.name}<small>{page===1?a.platform+" · ":""}{a.publisher||t("Издатель неизвестен")}</small></span></button></div>
 <span title={a.version}>{a.version||"—"}</span><span title={a.measured?t("Сумма размеров файлов в папке установки"):a.kb?t("Оценка из реестра"):"Нет данных"}>{cleanup?"—":a.measured&&a.kb===0?t("0 Б"):(a.measured||!a.kb?"":"≈ ")+bytes(a.kb)}</span><span title={a.folderDate&&a.date?t("Примерно · дата создания папки программы"):t("Дата из реестра")}>{a.folderDate&&a.date?"≈ ":""}{a.date.split("-").reverse().join(".")||"—"}</span>
 <button disabled={busy} className={actionable&&a.available&&!cleanup?"remove":"more"} onClick={()=>actionable&&a.available&&!cleanup?ask(a):inspect(a)}>{actionable&&a.available&&!cleanup?t("Удалить"):page===3?t("Сведения"):store(a)?t("Сведения"):page<2&&!a.available?t("Недоступно"):t("Сведения")}</button></div>)}
 {!visible.length&&<p>{!busy&&page<2&&!tab&&section.length&&!query?t("Нет доступных программ. Проверьте вкладку «Недоступно»."):busy?t("Чтение списка…"):query||tab?t("Нет совпадений. Попробуйте другой фильтр."):page===3?t("Возможных остатков не найдено."):t("В этом разделе пока нет программ.")}</p>}</article>
 <footer><div>{chosen.length?t("Выбрано")+" "+chosen.length+(cleanup?"":" · "+total(chosen)):t("Показано")+" "+visible.length+" "+t("из")+" "+section.length+(cleanup?"":" · "+total(visible))}
 <small>{!cleanup&&t("≈ оценка ·")+" "}{data.errors?t("Ошибок чтения")+" "+data.errors+" · ":""}{remaining?t("Уточнение размеров · осталось")+" "+remaining:prefs.icons&&rows.length>loaded?t("Значки")+" "+loaded+" "+t("из")+" "+rows.length:last?t("Обновлено в")+" "+last:""} </small></div>
 {actionable&&<button className="active" disabled={busy||!chosen.length} onClick={()=>reviewItems(chosen)}>{cleanup?t("Очистить выбранные"):mode==="demo"?t("Имитировать"):t("Удалить выбранные")} ({chosen.length})</button>}
 {mode==="preview"&&<small>{t("Для удаления запустите ClearShelf.exe без повышения прав")}</small>}</footer></>}
 {post.length>0&&<Modal title={t("После удаления остались данные")} label={t("Проверить остатки")} cancel={()=>setPost([])} accept={()=>{setPost([]);go(3);setSmart(true)}}><p>{t("Проверьте записи и папки в полной очистке. Они могут содержать настройки и документы.")}</p>{post.map(r=><p key={r.key}>{r.name} · {r.route}</p>)}</Modal>}
 {(review||detail)&&<DialogFrame cancel={close}><h2>{detail? <>{icon(detail)}{detail.name}</>:cleanup?t("Очистить выбранные записи?"):chosen.length===1?t("Удалить программу?"):t("Удалить программы (")+chosen.length+")?"}</h2>
 {detail?<><p>{detail.publisher} · {detail.version} · {t(detail.scope)}</p>
 <div className="explain"><b>{t(detail.route)}</b><p>{t(detail.explanation||detail.issue||"")||t("Команда найдена. Подлинность файла не проверялась.")}</p>{detail.explanation&&t(detail.issue||"")}</div>
 {info?.diagnostic&&!detail.available&&<p>{info.diagnostic}</p>}
 {info?<dl>{[[t("Размер"),(()=>{const row=rows.find(a=>a.key===detail.key);return row?.kb&&!cleanup?bytes(row.kb)+(row.measured?" "+t("· по файлам"):" "+t("· оценка Windows")):""})()],[t("Резервные копии"),detail.clean&&mode!=="demo"?info.backup:""],[t("Папка установки"),info.folder],[t("Файл удаления"),info.file],[t("Запись"),info.registry],[t("Найденные папки"),info.folders.join("\n")||t("Нет совпадений")]].map(([n,v])=>v?<div key={n}><dt>{n}</dt><dd>{v}</dd></div>:null)}</dl>:<p>{notice||t("Проверка папок…")}</p>}
  {detail.group==="leftovers"&&<p>{detail.clean?t("Можно убрать запись из списка Windows. Файлы останутся на месте."):t("Только просмотр. Для этой записи нельзя подтвердить безопасную очистку.")}</p>}
 {!detail.available&&page<2&&mode!=="demo"&&<><button disabled={notice===t("Поиск…")} onClick={()=>{note(t("Поиск…"));request("settings?key="+detail.key).then(note).catch(e=>note(e.message))}}>{t("Найти в Windows ↗")}</button><small role="status">{notice}</small></>}</>:<>
 <p>{mode==="demo"?t("Имитация без изменений на компьютере."):t("Деинсталляторы могут удалить настройки и данные программ.")}</p>
 {chosen.map(a=><div className="check" key={a.key}>{icon(a)}<div><b>{a.name}</b><small>{a.version} · {a.publisher||t(a.scope)}</small>{a.group==="system"&&<strong>{t("Общая библиотека. Другие программы могут перестать запускаться. Проверьте зависимости перед удалением.")}</strong>}{store(a)&&<strong>{t("Удалить из текущего профиля. Данные приложения могут быть потеряны.")}</strong>}{a.everyone&&<strong>{t("Для всех пользователей компьютера")}</strong>}{a.reviewCommand&&<><strong>{t("Проверьте команду мастера издателя перед запуском")}</strong><small>{a.reviewCommand}</small></>}{a.force&&<strong>{t("Принудительное удаление")}</strong>}</div></div>)}
 {!cleanup&&<label className="remember"><input type="checkbox" checked={automatic} onChange={e=>auto(e.target.checked)}/>{t("Проверить и очистить оставшуюся запись Windows с резервной копией")}</label>}
 {!cleanup&&!chosen.some(a=>store(a)||a.reviewCommand||a.force||a.everyone||a.group==="system")&&<label className="remember"><input id="skip" type="checkbox" checked={skip} onChange={e=>remember(e.target.checked)}/>{t("Больше не показывать")}</label>}
 {skip&&<small>{t("Вернуть подтверждение можно в «Настройки → Удаление программ».")}</small>}
 </>}
 <div className="controls"><button autoFocus disabled={saving} onClick={close}>{detail?t("Закрыть"):t("Отмена")}</button>
 {detail&&can(detail)&&actionable&&<button className="active" onClick={()=>ask(detail)}>{cleanup?t("Очистить запись"):t("Удалить")}</button>}
 {review&&<button className="active" disabled={saving} onClick={async()=>{
   if(skip&&!await save({...prefs,confirm:false})){close();return}
   run(chosen,true)
 }}>{mode==="demo"?t("Имитировать"):cleanup?t("Очистить"):t("Удалить")}</button>}</div></DialogFrame>}
 </main></div>
}
createRoot(document.getElementById("root")!).render(<Root/>)



















