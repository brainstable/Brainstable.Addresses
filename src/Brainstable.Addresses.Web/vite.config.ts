import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import react from '@vitejs/plugin-react'
import { loadEnv } from 'vite'
import { defineConfig } from 'vitest/config'

const projectRoot = path.dirname(fileURLToPath(import.meta.url))
const sweetyRoot = path.resolve(projectRoot, '../../vendor/sweety')
const sweetyVersion = (
  JSON.parse(readFileSync(path.join(sweetyRoot, 'package.json'), 'utf8')) as { version: string }
).version

// Sweety подключён git-сабмодулем и собирается Vite из исходников:
// опубликованной сборки в npm-реестре пока нет.
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, projectRoot, '')
  const apiTarget = env.VITE_API_PROXY_TARGET || 'http://localhost:5187'
  const proxy = {
    '/api': { target: apiTarget, changeOrigin: true },
    '/health': { target: apiTarget, changeOrigin: true },
    '/openapi': { target: apiTarget, changeOrigin: true },
    '/docs': { target: apiTarget, changeOrigin: true },
  }

  return {
    plugins: [react()],
    define: {
      __SWEETY_VERSION__: JSON.stringify(sweetyVersion),
    },
    resolve: {
      alias: {
        'sweety-map': path.join(sweetyRoot, 'src/index.js'),
      },
    },
    build: {
      // Собранный SPA раздаётся самим ASP.NET Core API из wwwroot.
      outDir: path.resolve(projectRoot, '../Brainstable.Addresses.Api/wwwroot'),
      emptyOutDir: true,
    },
    server: {
      port: 5173,
      strictPort: true,
      proxy,
    },
    preview: {
      port: 4173,
      strictPort: true,
      proxy,
    },
    test: {
      environment: 'jsdom',
      globals: true,
      setupFiles: ['./src/test/setup.ts'],
      css: true,
      restoreMocks: true,
      include: ['src/**/*.{test,spec}.{ts,tsx}'],
      exclude: ['e2e/**', 'node_modules/**', 'dist/**'],
    },
  }
})
