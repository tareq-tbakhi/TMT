/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

/**
 * Dev server on 4200 (the Keycloak client allows only that origin) with `/api` proxied to the gateway;
 * production serves both from one origin through nginx (deploy/nginx.conf).
 */
export default defineConfig({
  plugins: [react()],
  server: {
    port: 4200,
    strictPort: true,
    proxy: { '/api': { target: 'http://localhost:5000', changeOrigin: false } },
  },
  preview: { port: 4200, strictPort: true },
  build: {
    target: 'es2022',
    sourcemap: false,
    // Hashed files go under /assets/, which nginx caches for a year; index.html is never cached.
    assetsDir: 'assets',
  },
  test: {
    environment: 'jsdom',
    globals: true,
    setupFiles: ['src/test/setup.ts'],
    include: ['src/**/*.test.{ts,tsx}'],
    css: false,
    restoreMocks: true,
  },
});
