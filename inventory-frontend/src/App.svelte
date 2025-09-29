<script>
  import { onMount } from "svelte";
  import { analyzeInventoryImage, getInventoryItems } from "./lib/api";

  let items = [];
  let loading = true;
  let uploading = false;
  let error = "";
  let success = "";
  let info = "";
  let candidates = [];
  let resolutionNote = "";
  let selectedFile;
  let fileStatus = "";

  async function loadItems() {
    loading = true;
    error = "";

    try {
      const controller = new AbortController();
      items = await getInventoryItems(controller.signal);
    } catch (err) {
      error = err instanceof Error ? err.message : "Failed to load inventory.";
    } finally {
      loading = false;
    }
  }

  async function handleUpload(event) {
    event.preventDefault();

    if (!selectedFile) {
      error = "Please choose an image before uploading.";
      return;
    }

  uploading = true;
  error = "";
  success = "";
  info = "";
  resolutionNote = "";
  candidates = [];

    try {
      const controller = new AbortController();
      const result = await analyzeInventoryImage(selectedFile, controller.signal);

      if (result?.matched) {
        const productName = result.item?.productName ?? "item";
  const resolutionSource = result?.resolution?.source ?? "cache";
  const normalizedSource = resolutionSource.replace(/_/g, " ");
  const confidencePercent = ((result?.resolution?.confidence ?? 1) * 100).toFixed(1);
        success = `Added ${productName} to your inventory.`;
  resolutionNote = `Resolved via ${normalizedSource} signal (confidence ${confidencePercent}%).`;
        selectedFile = null;
        fileStatus = "";
        event.target.reset();
        await loadItems();
      } else {
        candidates = Array.isArray(result?.candidates) ? result.candidates : [];

        if (candidates.length > 0) {
          info =
            "We couldn't automatically resolve these items. Review the normalized text below and add anything manually if needed.";
        } else {
          info = "We couldn't recognize any product names in that image. Try a clearer photo and retry.";
        }
        selectedFile = null;
        fileStatus = "";
        event.target.reset();
      }
    } catch (err) {
      error = err instanceof Error ? err.message : "Unable to analyze image.";
    } finally {
      uploading = false;
    }
  }

  function handleFileChange(event) {
    const [file] = event.currentTarget.files;
    selectedFile = file ?? null;

    if (selectedFile) {
      fileStatus = `Selected: ${selectedFile.name}`;
      error = "";
    } else {
      fileStatus = "";
    }
  }

  onMount(loadItems);
</script>

<main>
  <header class="hero">
    <h1>Inventory Tracker</h1>
    <p>Upload a receipt or label to extract items and keep your pantry in sync with the API.</p>
  </header>

  <section class="card">
    <form on:submit|preventDefault={handleUpload} class="upload-form">
      <label class="file-input">
        <span>Select image</span>
        <input type="file" name="file" accept="image/*" on:change={handleFileChange} />
      </label>
      <button type="submit" disabled={uploading || !selectedFile}>
        {uploading ? "Analyzing…" : "Analyze image"}
      </button>
    </form>
    {#if fileStatus}
      <p class="status neutral small">{fileStatus}</p>
    {/if}
    {#if success}
      <p class="status success">{success}</p>
    {/if}
    {#if resolutionNote}
      <p class="status info small">{resolutionNote}</p>
    {/if}
    {#if info}
      <p class="status info">{info}</p>
    {/if}
    {#if error}
      <p class="status error">{error}</p>
    {/if}
    {#if candidates.length > 0}
      <div class="candidates">
        <h3>Unresolved candidates</h3>
        <ul>
          {#each candidates as candidate}
            <li>
              <div class="candidate-header">
                <strong>{candidate.normalizedRaw || candidate.productCore}</strong>
                {#if candidate.confidence !== undefined && candidate.confidence !== null}
                  <span class="score">{(candidate.confidence * 100).toFixed(1)}% confidence</span>
                {/if}
              </div>
              <div class="candidate-details">
                <span class="meta">Raw: {candidate.rawText}</span>
                {#if candidate.productCore && candidate.productCore !== candidate.normalizedRaw}
                  <span class="meta">Core: {candidate.productCore}</span>
                {/if}
                {#if candidate.expiresOn}
                  <span class="meta">Expires {new Date(candidate.expiresOn).toLocaleDateString()}</span>
                {/if}
              </div>
            </li>
          {/each}
        </ul>
      </div>
    {/if}
  </section>

  <section class="card">
    <header class="section-header">
      <h2>Inventory items</h2>
      <button class="link" type="button" on:click={loadItems} disabled={loading}>
        {loading ? "Refreshing…" : "Refresh"}
      </button>
    </header>

    {#if loading}
      <p class="placeholder">Loading items…</p>
    {:else if items.length === 0}
      <p class="placeholder">No items yet. Upload an image to get started.</p>
    {:else}
      <ul class="inventory-grid">
        {#each items as item}
          <li class="inventory-card">
            <h3>{item.productName}</h3>
            <dl>
              <div>
                <dt>Added</dt>
                <dd>{new Date(item.dateAdded).toLocaleString()}</dd>
              </div>
              {#if item.category}
                <div>
                  <dt>Category</dt>
                  <dd>{item.category}</dd>
                </div>
              {/if}
              {#if item.expirationDate}
                <div>
                  <dt>Expires</dt>
                  <dd>{new Date(item.expirationDate).toLocaleDateString()}</dd>
                </div>
              {/if}
            </dl>
          </li>
        {/each}
      </ul>
    {/if}
  </section>
</main>

<style>
  main {
    max-width: 960px;
    margin: 0 auto;
    padding: 3rem 1.5rem 4rem;
    display: flex;
    flex-direction: column;
    gap: 2rem;
  }

  .hero {
    text-align: center;
  }

  .hero h1 {
    margin-bottom: 0.5rem;
    font-size: clamp(2.2rem, 3vw, 2.75rem);
    color: #0f172a;
  }

  .hero p {
    margin: 0 auto;
    max-width: 620px;
    color: #475569;
  }

  .card {
    background: rgba(255, 255, 255, 0.9);
    border-radius: 18px;
    padding: 1.75rem;
    box-shadow: 0 24px 60px -42px rgba(15, 23, 42, 0.7);
    backdrop-filter: blur(6px);
  }

  .upload-form {
    display: flex;
    flex-wrap: wrap;
    gap: 1rem;
    align-items: center;
    justify-content: center;
  }

  .file-input {
    position: relative;
    overflow: hidden;
    display: inline-flex;
    align-items: center;
    gap: 0.5rem;
    padding: 0.85rem 1.4rem;
    border-radius: 999px;
    background: #1d4ed8;
    color: #fff;
    cursor: pointer;
    transition: transform 0.2s ease;
  }

  .file-input:hover {
    transform: translateY(-1px);
  }

  .file-input input {
    position: absolute;
    inset: 0;
    opacity: 0;
    cursor: pointer;
  }

  button {
    padding: 0.85rem 1.6rem;
    border-radius: 999px;
    border: none;
    background: #0f172a;
    color: #fff;
    cursor: pointer;
    font-weight: 600;
    transition: background 0.2s ease, transform 0.2s ease;
  }

  button:hover:not(:disabled) {
    background: #1d4ed8;
    transform: translateY(-1px);
  }

  button:disabled {
    cursor: not-allowed;
    background: #94a3b8;
  }

  .status {
    margin-top: 1rem;
    text-align: center;
    font-weight: 600;
  }

  .status.success {
    color: #0f766e;
  }

  .status.info {
    color: #2563eb;
  }

  .status.neutral {
    color: #475569;
  }

  .status.error {
    color: #dc2626;
  }

  .status.small {
    font-size: 0.9rem;
  }

  .candidates {
    margin-top: 1.5rem;
    padding-top: 1.25rem;
    border-top: 1px solid rgba(148, 163, 184, 0.35);
  }

  .candidates h3 {
    margin: 0 0 0.75rem;
    font-size: 1.1rem;
    color: #0f172a;
  }

  .candidates ul {
    list-style: none;
    padding: 0;
    margin: 0;
    display: grid;
    gap: 0.75rem;
  }

  .candidates li {
    display: flex;
    flex-direction: column;
    gap: 0.35rem;
    padding: 0.85rem 1rem;
    border-radius: 12px;
    background: rgba(37, 99, 235, 0.08);
  }

  .candidate-header {
    display: flex;
    flex-wrap: wrap;
    gap: 0.5rem;
    align-items: center;
    justify-content: space-between;
  }

  .candidate-header strong {
    color: #0f172a;
    font-size: 1rem;
  }

  .candidate-details {
    display: flex;
    flex-direction: column;
    gap: 0.25rem;
  }

  .score {
    font-size: 0.85rem;
    color: #1d4ed8;
    font-weight: 600;
  }

  .meta {
    font-size: 0.85rem;
    color: #475569;
  }

  .section-header {
    display: flex;
    align-items: baseline;
    justify-content: space-between;
    gap: 1rem;
    margin-bottom: 1.5rem;
  }

  .section-header h2 {
    margin: 0;
    font-size: 1.65rem;
    color: #0f172a;
  }

  .link {
    background: none;
    color: #2563eb;
    padding: 0;
  }

  .link:hover:not(:disabled) {
    color: #1d4ed8;
    transform: none;
  }

  .placeholder {
    margin: 0;
    color: #64748b;
    text-align: center;
  }

  .inventory-grid {
    list-style: none;
    padding: 0;
    margin: 0;
    display: grid;
    gap: 1.25rem;
    grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
  }

  .inventory-card {
    padding: 1.2rem;
    border-radius: 16px;
    background: linear-gradient(160deg, rgba(59, 130, 246, 0.15), rgba(59, 130, 246, 0.05));
    border: 1px solid rgba(148, 163, 184, 0.35);
  }

  .inventory-card h3 {
    margin: 0 0 1rem;
    color: #0f172a;
    font-size: 1.2rem;
  }

  dl {
    margin: 0;
    display: grid;
    gap: 0.75rem;
  }

  dt {
    font-weight: 600;
    color: #1e293b;
    font-size: 0.85rem;
  }

  dd {
    margin: 0;
    color: #475569;
  }

  @media (max-width: 640px) {
    .card {
      padding: 1.25rem;
    }

    .section-header {
      flex-direction: column;
      align-items: flex-start;
    }

    button {
      width: 100%;
    }

    .upload-form {
      flex-direction: column;
    }

    .file-input,
    button {
      width: 100%;
      justify-content: center;
    }
  }
</style>