import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
// Dev: proxy /api to the ASP.NET Core API. Production: API serves dist/ itself.
export default defineConfig({
  plugins: [react()],
  server: { proxy: { '/api': 'http://localhost:5000' } },
  build: { outDir: '../Nudra.Api/wwwroot', emptyOutDir: true }
});
