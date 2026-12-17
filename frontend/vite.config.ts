import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

const api = "http://localhost:8080";
const paths = ["/now", "/students", "/tutors", "/rooms", "/bookings", "/import-issues"];

export default defineConfig({
  plugins: [react()],
  server: { proxy: Object.fromEntries(paths.map((p) => [p, api])) },
});
