const DEFAULT_BASE = "/api";
const API_BASE = import.meta.env.VITE_API_BASE_URL ?? DEFAULT_BASE;

async function handleResponse(response) {
  if (!response.ok) {
    const message = await response.text();
    throw new Error(message || `Request failed with status ${response.status}`);
  }

  if (response.headers.get("content-type")?.includes("application/json")) {
    return response.json();
  }

  return null;
}

export async function getInventoryItems(signal) {
  const response = await fetch(`${API_BASE}/items`, { signal });
  const data = await handleResponse(response);
  return Array.isArray(data) ? data : [];
}

export async function analyzeInventoryImage(file, signal) {
  const formData = new FormData();
  formData.append("file", file);

  const response = await fetch(`${API_BASE}/analyze`, {
    method: "POST",
    body: formData,
    signal
  });

  return handleResponse(response);
}