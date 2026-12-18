import tailwindcss from '@tailwindcss/vite'
export default {
  plugins:[tailwindcss()],
  base:'./',
  build:{
    target:'chrome120',cssCodeSplit:false,
    rolldownOptions:{output:{codeSplitting:false,entryFileNames:'app.js',assetFileNames:'app[extname]'}}
  }
}
