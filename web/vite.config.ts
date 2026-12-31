import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  // Derlenen arayüzü API sunar; günlük kullanımda tek süreç yeter.
  build: { outDir: '../src/MyCar.Api/wwwroot', emptyOutDir: true },
  server: { proxy: { '/api': 'http://localhost:5249' } },
})
