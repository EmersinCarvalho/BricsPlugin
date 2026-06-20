import React from "react";
import { createRoot } from "react-dom/client";
import { App } from "./pages/App";
import "./styles.css";

const rootElement = document.getElementById("root");

if (!rootElement) {
  throw new Error("Elemento root não encontrado.");
}

window.addEventListener("error", (event) => {
  console.error(event.error instanceof Error ? event.error.stack : event.message);
});

window.addEventListener("unhandledrejection", (event) => {
  console.error(event.reason instanceof Error ? event.reason.stack : String(event.reason));
});

createRoot(rootElement).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>
);
