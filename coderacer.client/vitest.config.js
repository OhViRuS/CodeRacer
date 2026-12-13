import { defineConfig, mergeConfig } from 'vitest/config';
import viteConfig from './vite.config.js';

// Reuses the plugins and the '@' alias from vite.config.js, so the two cannot drift.
// vite.config.js creates HTTPS dev certificates only in 'serve' mode, which Vitest
// also uses. Tests do not need a dev server, so it is loaded as a build here and
// no certificates are created or read.
export default mergeConfig(
    viteConfig({ command: 'build', mode: 'test' }),
    defineConfig({
        test: {
            environment: 'jsdom',
            setupFiles: ['./src/test/setup.js'],
            include: ['src/**/*.test.{js,jsx}'],
            coverage: {
                provider: 'v8',
                // Cobertura is the format scripts/coverage.ps1 merges with the back-end report.
                reporter: ['cobertura', 'text-summary'],
                reportsDirectory: './coverage',
                // Every source file counts, so code that no test imports shows up as 0%
                // instead of disappearing from the report. Only the tests themselves and
                // their setup are left out.
                include: ['src/**/*.{js,jsx}'],
                exclude: ['src/**/*.test.{js,jsx}', 'src/test/**']
            }
        }
    })
);
