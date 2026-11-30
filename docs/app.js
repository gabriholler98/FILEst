'use strict';

const ui = Object.fromEntries([
  'drop-zone', 'select-files', 'file-input', 'file-count', 'empty-list', 'file-list',
  'save-list', 'copy-list', 'download-list', 'clear-list', 'status', 'install-app'
].map(id => [id, document.getElementById(id)]));

let batch = null;
let saving = false;
let installPrompt = null;

function showStatus(message, kind = '') {
  ui.status.textContent = message;
  ui.status.dataset.kind = kind;
}

function render() {
  const count = batch?.files.length ?? 0;
  ui['file-count'].textContent = `${count} file`;
  ui['empty-list'].hidden = count > 0;
  ui['file-list'].hidden = count === 0;
  ui['file-list'].value = batch?.text ?? '';
  for (const id of ['save-list', 'copy-list', 'download-list', 'clear-list']) {
    ui[id].disabled = count === 0 || saving;
  }
  ui['select-files'].disabled = saving;
}

function copyWithSelection() {
  const previousFocus = document.activeElement;
  const field = ui['file-list'];
  field.focus({ preventScroll: true });
  field.select();
  try {
    if (document.execCommand('copy')) {
      previousFocus?.focus({ preventScroll: true });
      return true;
    }
  } catch {
    // Clipboard permissions differ between browsers.
  }
  return false;
}

async function copyBatch(current, manual = false) {
  let copied = false;
  try {
    await navigator.clipboard.writeText(current.text);
    copied = true;
  } catch {
    if (batch === current && manual) copied = copyWithSelection();
  }
  if (batch !== current || saving) return;
  if (copied) {
    showStatus('Nomi copiati negli appunti. Puoi incollarli con Ctrl+V.');
  } else if (manual) {
    showStatus('L’elenco è selezionato. Premi Ctrl+C per copiarlo.', 'error');
  } else {
    showStatus('Elenco pronto. Premi Copia per copiarlo negli appunti.');
  }
}

function importFiles(files) {
  if (saving || !files.length) return;
  batch = {
    files,
    text: files.map(({ file }) => filestNames.withoutExtension(file.name)).join('\n')
  };
  render();
  showStatus('Elenco pronto.');
  void copyBatch(batch);
}

function txtBlob(text) {
  return new Blob([`${text.replace(/\r?\n/g, '\r\n')}\r\n`], { type: 'text/plain;charset=utf-8' });
}

async function directoryContainsFiles(directory, files) {
  for (const { file, handle } of files) {
    try {
      const candidate = await directory.getFileHandle(file.name);
      const original = await handle;
      if (original && !await candidate.isSameEntry(original)) return false;
      if (!original) {
        const localFile = await candidate.getFile();
        if (localFile.size !== file.size || localFile.lastModified !== file.lastModified) return false;
      }
    } catch (error) {
      if (error.name === 'NotFoundError' || error.name === 'TypeMismatchError') return false;
      throw error;
    }
  }
  return true;
}

async function availableName(directory) {
  for (let number = 1; ; number++) {
    const name = number === 1 ? 'FILEst.txt' : `FILEst (${number}).txt`;
    try {
      await directory.getFileHandle(name);
    } catch (error) {
      if (error.name === 'NotFoundError') return name;
      if (error.name !== 'TypeMismatchError') throw error;
    }
  }
}

async function writeList(handle, blob) {
  const writable = await handle.createWritable();
  try {
    await writable.write(blob);
    await writable.close();
  } catch (error) {
    await writable.abort().catch(() => {});
    throw error;
  }
}

async function saveInFolder() {
  if (!batch || saving) return;
  if (!window.showDirectoryPicker) {
    showStatus('Apri FILEst in Chrome o Edge per scegliere la cartella, oppure usa Scarica TXT.', 'error');
    return;
  }

  const current = batch;
  saving = true;
  render();
  showStatus('Scegli la cartella che contiene i file selezionati.');
  try {
    const directory = await window.showDirectoryPicker({ id: 'filest-source', mode: 'readwrite' });
    if (!await directoryContainsFiles(directory, current.files)) {
      showStatus('La cartella deve contenere tutti i file selezionati. Lavora con una cartella per volta.', 'error');
      return;
    }
    const name = await availableName(directory);
    const output = await directory.getFileHandle(name, { create: true });
    await writeList(output, txtBlob(current.text));
    showStatus(`Salvato ${name} nella cartella «${directory.name}».`);
  } catch (error) {
    if (error.name === 'AbortError') {
      showStatus('Scelta della cartella annullata.');
    } else {
      showStatus('Il browser non ha potuto salvare nella cartella. Verifica i permessi oppure usa Scarica TXT.', 'error');
    }
  } finally {
    saving = false;
    render();
    ui['save-list'].focus({ preventScroll: true });
  }
}

ui['select-files'].addEventListener('click', () => ui['file-input'].click());
ui['file-input'].addEventListener('change', () => {
  const files = Array.from(ui['file-input'].files, file => ({ file }));
  importFiles(files);
  ui['file-input'].value = '';
});

const dropZone = ui['drop-zone'];
let dragDepth = 0;

function hasFiles(event) {
  return event.dataTransfer?.types.includes('Files');
}

window.addEventListener('dragover', event => {
  if (!hasFiles(event)) return;
  event.preventDefault();
  event.dataTransfer.dropEffect = dropZone.contains(event.target) && !saving ? 'copy' : 'none';
});

window.addEventListener('drop', event => {
  if (hasFiles(event)) event.preventDefault();
  dragDepth = 0;
  dropZone.classList.remove('dragging');
});

dropZone.addEventListener('dragenter', event => {
  if (!hasFiles(event) || saving) return;
  event.preventDefault();
  dragDepth++;
  dropZone.classList.add('dragging');
});

dropZone.addEventListener('dragleave', () => {
  dragDepth = Math.max(0, dragDepth - 1);
  if (!dragDepth) dropZone.classList.remove('dragging');
});

dropZone.addEventListener('drop', event => {
  if (!hasFiles(event) || saving) return;
  event.preventDefault();
  const items = Array.from(event.dataTransfer.items ?? []).filter(item => item.kind === 'file');
  const files = [];
  if (items.length) {
    for (const item of items) {
      if (item.webkitGetAsEntry?.()?.isDirectory) continue;
      const file = item.getAsFile();
      if (file) files.push({ file, handle: item.getAsFileSystemHandle?.().catch(() => null) });
    }
  } else {
    for (const file of event.dataTransfer.files) files.push({ file });
  }
  if (files.length) importFiles(files);
  else showStatus('Trascina o seleziona i singoli file da elencare.', 'error');
});

ui['save-list'].addEventListener('click', saveInFolder);
ui['copy-list'].addEventListener('click', () => { if (batch) void copyBatch(batch, true); });
ui['clear-list'].addEventListener('click', () => {
  batch = null;
  render();
  showStatus('Elenco svuotato.');
  ui['select-files'].focus();
});

ui['download-list'].addEventListener('click', () => {
  if (!batch) return;
  const url = URL.createObjectURL(txtBlob(batch.text));
  const link = document.createElement('a');
  link.href = url;
  link.download = 'FILEst.txt';
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
});

if ('serviceWorker' in navigator && /^https?:$/.test(location.protocol)) {
  navigator.serviceWorker.register('./sw.js').catch(error => console.warn('Modalità offline:', error));
}

window.addEventListener('beforeinstallprompt', event => {
  event.preventDefault();
  installPrompt = event;
  ui['install-app'].hidden = false;
});

ui['install-app'].addEventListener('click', async () => {
  if (!installPrompt) return;
  const prompt = installPrompt;
  installPrompt = null;
  ui['install-app'].hidden = true;
  await prompt.prompt();
});
