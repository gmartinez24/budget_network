import vue from '@vitejs/plugin-vue';
import { defineConfig } from 'vite';

export default defineConfig({
    plugins: [vue()],
    build: {
        outDir: '../wwwroot',
        emptyOutDir: false
    },
    server: {
        proxy: {
            '/api': 'http://localhost:8080'
        }
    }
});
