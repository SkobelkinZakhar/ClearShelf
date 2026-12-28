export const buildVersion="0.33.0"
const tagPattern=/^v?(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})(?:\.(0|[1-9]\d{0,8}))?$/
function parts(tag:string){
 const match=tagPattern.exec(tag)
 if(!match)throw Error("Invalid release version")
 return match.slice(1).map(n=>Number(n||0))
}

export function parseRelease(data:any){
 if(!data||data.draft||data.prerelease||typeof data.tag_name!=="string")throw Error("Invalid release")
 const tag:string=data.tag_name
 const version=parts(tag)
 const body=typeof data.body==="string"?data.body:""
 const marker=/^\s*<!--\s*clearshelf-update:\s*(normal|important|critical)\s*-->/i
 const level=body.match(marker)?.[1].toLowerCase()||"normal"
 const notes=body.replace(marker,"").replace(/\[([^\]]+)\]\(https?:\/\/[^)]+\)/g,"$1").trim()
 return {tag,level,notes,newerThan(current:string){
  const installed=parts(current)
  return (version.map((n,i)=>n-installed[i]).find(n=>n!==0)??0)>0
 }}
}

export async function latestRelease(signal:AbortSignal){
 const response=await fetch("https://api.github.com/repos/SkobelkinZakhar/ClearShelf/releases/latest",
  {signal,credentials:"omit",referrerPolicy:"no-referrer",redirect:"error",cache:"no-store"})
 if(!response.ok)throw Error("Release unavailable")
 return parseRelease(await response.json())
}

export function notification(info:ReturnType<typeof parseRelease>,current:string,snooze:string,now=Date.now()){
 if(!info.newerThan(current))return
 if(info.level==="critical")return "critical"
 const [tag,until]=snooze.split(":")
 if(info.level==="important"&&!(tag===info.tag&&Number(until)>now))return "important"
}
