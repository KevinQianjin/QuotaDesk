// After npm version, run node version.mjs --write to update Windows metadata and docs.
import {readFileSync,writeFileSync} from 'node:fs'
const path=name=>new URL(name,import.meta.url)
const read=name=>readFileSync(path(name),'utf8')
const {version}=JSON.parse(read('package.json'))
const parts=/^(\d+\.\d+\.\d+)(?:-beta\.(\d+))?$/.exec(version)
if(!parts)throw Error('Expected a three-part Windows version, optionally followed by -beta.N')
const lock=JSON.parse(read('package-lock.json'))
if(lock.version!==version||lock.packages[''].version!==version)throw Error('Update package-lock.json')
const pe=parts[1]+'.'+(parts[2]??'0')
function sync(name,rules){
  const source=read(name)
  let result=source
  for(const [pattern,replacement] of rules){
    if(!pattern.test(result))throw Error('Missing version field in '+name)
    result=result.replace(pattern,replacement)
  }
  if(source===result)return
  if(!process.argv.includes('--write'))throw Error('Run node version.mjs --write to update '+name)
  writeFileSync(path(name),result)
}
for(const file of ['../src/Program.cs','../helper/MonitorLauncher.cs','../helper/AntigravityCheck.cs'])sync(file,[
  [/\[assembly: AssemblyVersion\("[\d.]+"\)\]/,'[assembly: AssemblyVersion("'+pe+'")]'],
  [/\[assembly: AssemblyFileVersion\("[\d.]+"\)\]/,'[assembly: AssemblyFileVersion("'+pe+'")]'],
  [/\[assembly: AssemblyInformationalVersion\(".*?"\)\]/,'[assembly: AssemblyInformationalVersion("'+version+'")]']
])
for(const file of ['app.manifest','../assets/app.manifest'])sync(file,[[/<assemblyIdentity version="[\d.]+"/,'<assemblyIdentity version="'+pe+'"']])
for(const file of ['../README.md','README.md','Quick-start.txt','Model-Inspector.md'])sync(file,[[/QuotaDesk \d+\.\d+\.\d+(?:-beta\.\d+| Beta \d+)?/,'QuotaDesk '+version]])
