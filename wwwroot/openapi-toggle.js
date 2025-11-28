(function(){
  const STORAGE_KEY = 'openapi.includeFieldDescriptions';

  function parseQuery(url) {
    const u = new URL(url, window.location.origin);
    return u;
  }
  function setQueryParam(urlString, key, value) {
    const u = parseQuery(urlString);
    if (value == null) u.searchParams.delete(key); else u.searchParams.set(key, String(value));
    return u.toString();
  }
  function getStoredSetting() { try { const v = localStorage.getItem(STORAGE_KEY); if (v === null) return null; return v === 'true'; } catch (e) { return null; } }
  function setStoredSetting(val) { try { localStorage.setItem(STORAGE_KEY, val ? 'true' : 'false'); } catch (e) {} }

  function readCurrentSetting() {
    const q = new URLSearchParams(window.location.search);
    if (q.has('includeFieldDescriptions')) { const v = q.get('includeFieldDescriptions'); if (v !== null) return v.toLowerCase() !== 'false'; }
    const stored = getStoredSetting(); if (stored !== null) return stored; return true;
  }

  // Floating UI
  function createToggleUi() {
    const existing = document.getElementById('openapi-toggle-container');
    if (existing) return { container: existing, checkbox: existing.querySelector('#openapi-include-field-descriptions') };

    const container = document.createElement('div');
    container.id = 'openapi-toggle-container';
    Object.assign(container.style, {
      position: 'fixed', top: '12px', right: '12px', zIndex: '9999', background: 'rgba(255,255,255,0.95)', border: '1px solid #ddd', padding: '8px 10px', borderRadius: '6px', boxShadow: '0 2px 6px rgba(0,0,0,0.08)', fontFamily: 'Segoe UI, Roboto, Helvetica, Arial, sans-serif', fontSize: '13px'
    });

    const label = document.createElement('label'); label.style.display = 'flex'; label.style.alignItems = 'center'; label.style.gap = '8px';
    const checkbox = document.createElement('input'); checkbox.type = 'checkbox'; checkbox.id = 'openapi-include-field-descriptions';
    const span = document.createElement('span'); span.textContent = 'Show field descriptions';
    label.appendChild(checkbox); label.appendChild(span); container.appendChild(label);
    const hint = document.createElement('div'); hint.style.marginTop = '6px'; hint.style.fontSize = '11px'; hint.style.color = '#666'; hint.textContent = 'Reloads OpenAPI viewer when changed.'; container.appendChild(hint);
    document.documentElement.appendChild(container);
    return { container, checkbox };
  }

  function findOpenApiIframe() { const iframes = Array.from(document.getElementsByTagName('iframe')); for (const f of iframes) { try { const src = f.getAttribute('src') || ''; if (src.includes('/openapi/') || src.toLowerCase().includes('openapi')) return f; } catch (e){} } return null; }
  function findElementWithDataOpenApiUrl() { return document.querySelector('[data-openapi-url]'); }

  function applySetting(useDescriptions, save) {
    if (save) setStoredSetting(useDescriptions);
    const iframe = findOpenApiIframe(); if (iframe) { const cur = iframe.getAttribute('src') || window.location.href; const newUrl = setQueryParam(cur, 'includeFieldDescriptions', useDescriptions); iframe.setAttribute('src', newUrl); return; }
    const el = findElementWithDataOpenApiUrl(); if (el) { const cur = el.getAttribute('data-openapi-url') || ''; if (cur) { const newUrl = setQueryParam(cur, 'includeFieldDescriptions', useDescriptions); el.setAttribute('data-openapi-url', newUrl); try { window.location.reload(); } catch(e){ location.reload(); } return; } }
    const href = window.location.href; if (href.includes('/openapi/')) { const newHref = setQueryParam(href, 'includeFieldDescriptions', useDescriptions); window.location.replace(newHref); return; }
    const newPage = setQueryParam(window.location.href, 'includeFieldDescriptions', useDescriptions); window.location.replace(newPage);
  }

  function createFloatingToggle() {
    const { container, checkbox } = createToggleUi();
    const current = readCurrentSetting(); checkbox.checked = current;
    checkbox.addEventListener('change', function () { const val = !!checkbox.checked; applySetting(val, true); syncConfigPanelCheckbox(val); });
    return { container, checkbox };
  }

  // --- Integration with Scalar Configuration Panel ---
  function insertIntoScalarConfigPanel() {
    // Find a modal/panel that likely contains 'Layout Options' or 'Scalar Configuration'
    const nodes = Array.from(document.querySelectorAll('div, section, aside'));
    for (const node of nodes) {
      try {
        if (!node.textContent) continue;
        const txt = node.textContent.trim();
        if (!txt) continue;
        if (txt.includes('Layout Options') || txt.includes('Scalar Configuration') || /Layout\s*Options/i.test(txt)) {
          // find a container where other layout option rows exist
          const potential = node.querySelectorAll('div, li');
          // avoid duplicates
          if (node.querySelector('#scalar-openapi-descriptions-row')) return true;

          const row = document.createElement('div');
          row.id = 'scalar-openapi-descriptions-row';
          row.style.display = 'flex'; row.style.justifyContent = 'space-between'; row.style.alignItems = 'center'; row.style.padding = '8px 12px'; row.style.borderTop = '1px solid rgba(0,0,0,0.04)';

          const label = document.createElement('div'); label.style.flex = '1'; label.style.fontSize = '13px'; label.textContent = 'Show field descriptions';
          const control = document.createElement('div'); control.style.marginLeft = '12px';
          const checkbox = document.createElement('input'); checkbox.type = 'checkbox'; checkbox.id = 'scalar-openapi-include-field-descriptions'; checkbox.checked = readCurrentSetting();

          checkbox.addEventListener('change', function () {
            const val = !!checkbox.checked; setStoredSetting(val); applySetting(val, false); const floating = document.getElementById('openapi-toggle-container'); if (floating) floating.style.display = 'none'; const floatingCb = document.getElementById('openapi-include-field-descriptions'); if (floatingCb) floatingCb.checked = val; });

          control.appendChild(checkbox); row.appendChild(label); row.appendChild(control);

          // Insert near the top of layout options container if possible
          if (potential && potential.length > 0) {
            // try to insert before first potential option element
            const first = potential[0];
            first.parentElement.insertBefore(row, first);
          } else {
            node.appendChild(row);
          }

          // Hide floating toggle when panel present
          const floating = document.getElementById('openapi-toggle-container'); if (floating) floating.style.display = 'none';

          // Observe removal of this node to restore floating toggle
          const observer = new MutationObserver((mutations) => {
            for (const m of mutations) {
              for (const removed of m.removedNodes) {
                if (removed instanceof Element && removed.contains && removed.contains(row)) {
                  const f = document.getElementById('openapi-toggle-container'); if (f) f.style.display = '';
                }
              }
            }
          });
          observer.observe(node.parentElement || document.body, { childList: true, subtree: true });

          return true;
        }
      } catch(e){}
    }
    return false;
  }

  function syncConfigPanelCheckbox(val) { const cb = document.getElementById('scalar-openapi-include-field-descriptions'); if (cb) cb.checked = val; }

  function observeForConfigPanel() {
    const observer = new MutationObserver((mutations) => {
      for (const m of mutations) {
        for (const node of m.addedNodes) {
          try {
            if (!(node instanceof Element)) continue;
            if (node.textContent && (node.textContent.includes('Scalar Configuration') || node.textContent.includes('Layout Options'))) {
              if (insertIntoScalarConfigPanel()) return;
            }
          } catch(e){}
        }
      }
    });
    observer.observe(document.body, { childList: true, subtree: true });
    setTimeout(insertIntoScalarConfigPanel, 500);
  }

  // Init
  function init() {
    const floating = createFloatingToggle();
    observeForConfigPanel();
  }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', init); else init();
})();
