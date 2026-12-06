import { fileURLToPath, URL } from 'node:url';

import { defineConfig } from 'vitest/config';
import plugin from '@vitejs/plugin-react';

// Kept separate from vite.config.js, which creates HTTPS dev certificates
// whenever Vite runs in 'serve' mode. Vitest runs in that mode too, so with
// the shared config every test run would create or read those certificates.
// Tests do not need a dev server, so they use this config instead.
export default defineConfig({
    plugins: [plugin()],
    resolve: {
        alias: {
            '@': fileURLToPath(new URL('./src', import.meta.url))
        }
    },
    test: {
        environment: 'jsdom',
        setupFiles: ['./src/test/setup.js'],
        include: ['src/**/*.test.{js,jsx}']
    }
});
