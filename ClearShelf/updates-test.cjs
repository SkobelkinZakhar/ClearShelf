const assert=require("node:assert/strict")
const fs=require("node:fs")
const ts=require("typescript")
const api={}
new Function("exports",ts.transpile(fs.readFileSync("updates.ts","utf8"),{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2021}))(api)
const {parseRelease,notification,buildVersion}=api
assert.ok(fs.readFileSync("ClearShelf.csproj","utf8").includes("<Version>"+buildVersion+"</Version>"))
const release=(level,tag_name="v0.32.1")=>parseRelease({tag_name,body:"<!-- clearshelf-update: "+level+" -->\nFix"})
const important=release("important")
assert.equal(important.notes,"Fix")
assert.equal(notification(important,"0.9",""),"important")
assert.equal(notification(important,"0.32","v0.32.1:101",100),undefined)
assert.equal(notification(important,"0.32","v0.32.1:101",101),"important")
assert.equal(notification(important,"0.32","v0.32.0:101",100),"important")
assert.equal(notification(release("critical"),"0.32","v0.32.1:101",100),"critical")
for(const v of ["0.32.1","0.33","1.0"])assert.equal(notification(release("critical"),v,""),undefined)
for(const level of ["normal","unknown"])assert.equal(notification(release(level),"0.32",""),undefined)
assert.equal(parseRelease({tag_name:"v1.0"}).level,"normal")
for(const tag of ["v0.32.2-beta","../test","v1.1?x",""])assert.throws(()=>release("critical",tag))
for(const field of ["draft","prerelease"])assert.throws(()=>parseRelease({tag_name:"v1.0",[field]:true}))
global.fetch=async(url,options)=>{
 assert.equal(options.credentials,"omit")
 assert.equal(options.referrerPolicy,"no-referrer")
 return {ok:false,status:403}
}
assert.rejects(api.latestRelease(new AbortController().signal),/Release unavailable/)
