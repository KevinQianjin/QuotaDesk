// After npm version, run node version.mjs --write to update Windows metadata and docs.
import {readFileSync,writeFileSync} from 'node:fs'
const path=name=>new URL(name,import.meta.url)
const read=name=>readFileSync(path(name),'utf8')
const {version}=JSON.parse(read('package.json'))
if(!/^\d+\.\d+\.\d+-beta\.\d+$/.test(version))throw Error('Expected a Windows beta version')
const lock=JSON.parse(read('package-lock.json'))
if(lock.version!==version||lock.packages[''].version!==version)throw Error('Update package-lock.json')
const pe=version.replace('-beta.','.')
const heading=version.replace('-beta.',' Beta ')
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
sync('../src/Program.cs',[
  [/\[assembly: AssemblyVersion\("[\d.]+"\)\]/,'[assembly: AssemblyVersion("'+pe+'")]'],
  [/\[assembly: AssemblyFileVersion\("[\d.]+"\)\]/,'[assembly: AssemblyFileVersion("'+pe+'")]'],
  [/\[assembly: AssemblyInformationalVersion\(".*?"\)\]/,'[assembly: AssemblyInformationalVersion("'+version+'")]']
])
sync('app.manifest',[[/<assemblyIdentity version="[\d.]+"/,'<assemblyIdentity version="'+pe+'"']])
for(const file of ['../README.md','README.md','Quick-start.txt'])sync(file,[[/QuotaDesk [\d.]+ Beta \d+/,'QuotaDesk '+heading]])
