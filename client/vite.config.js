import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// strictPort: the API only allows requests from http://localhost:5173 (CORS), so never fall back to another port.
export default defineConfig({
  plugins: [react()],
  server: { port: 5173, strictPort: true }
});
