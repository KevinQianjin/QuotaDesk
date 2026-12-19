import tailwindcss from '@tailwindcss/vite'
import {readFileSync} from 'node:fs'
const version=JSON.parse(readFileSync(new URL('./package.json',import.meta.url),'utf8')).version
export default {
  define:{'import.meta.env.VITE_DESKTOP_VERSION':JSON.stringify(version.replace('-beta.',' Beta '))},
  plugins:[tailwindcss()],
  base:'./',
  build:{
    target:'chrome120',cssCodeSplit:false,
    rolldownOptions:{output:{codeSplitting:false,entryFileNames:'app.js',assetFileNames:'app[extname]'}}
  }
}
