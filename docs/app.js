'use strict';

const ui = Object.fromEntries([
  'drop-zone', 'select-files', 'select-label', 'file-input', 'file-count', 'file-list',
  'include-extensions', 'create-txt', 'save-list', 'copy-list', 'download-list', 'clear-list', 'status', 'install-app',
  'list-folder', 'entry-picker', 'picker-location', 'picker-up', 'picker-all', 'picker-items',
  'picker-message', 'picker-add', 'picker-cancel'
].map(id => [id, document.getElementById(id)]));

const canChooseFolder = typeof window.showDirectoryPicker === 'function';
let batch = null;
let busy = false;
let installPrompt = null;

function showStatus(message, kind = '') {
  ui.status.textContent = message;
  ui.status.dataset.kind = kind;
}

function render() {
  const count = batch?.entries.length ?? 0;
  ui['file-count'].textContent = `${count} ${count === 1 ? 'elemento' : 'elementi'}`;
  ui['file-list'].value = batch?.text ?? '';
  for (const id of ['copy-list', 'clear-list']) {
    ui[id].disabled = count === 0 || busy;
  }
  for (const id of ['select-files', 'list-folder', 'include-extensions']) ui[id].disabled = busy;
  ui['create-txt'].disabled = busy || !batch;
  const withTxt = ui['create-txt'].checked;
  ui['save-list'].hidden = !withTxt || !canChooseFolder || !!batch?.saved;
  ui['save-list'].disabled = busy || !batch || batch.saved;
  ui['download-list'].hidden = !withTxt || !batch?.directory || batch.saved;
  ui['download-list'].disabled = busy;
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
  if (batch !== current || busy) return;
  if (copied) {
    showStatus('Copiato negli appunti');
  } else if (manual) {
    showStatus('L’elenco è selezionato. Premi Ctrl+C per copiarlo.', 'error');
  } else {
    showStatus('Elenco pronto. Premi Copia per copiarlo negli appunti.');
  }
}

function formatList(entries) {
  const withExtensions = ui['include-extensions'].checked;
  return entries.map(({ name, kind }) => kind === 'directory' || withExtensions ? name : filestNames.withoutExtension(name)).join('\n');
}

function importEntries(entries, directory = null) {
  if (!entries.length) return;
  ui['create-txt'].checked = false;
  batch = {
    entries,
    directory,
    saved: false,
    text: formatList(entries)
  };
  render();
  showStatus('');
  void copyBatch(batch);
}

function txtBlob(text) {
  return new Blob([`${text.replace(/\r?\n/g, '\r\n')}\r\n`], { type: 'text/plain;charset=utf-8' });
}

async function directoryContainsEntries(directory, entries) {
  for (const { kind, name, file, handle } of entries) {
    try {
      const candidate = kind === 'directory' ? await directory.getDirectoryHandle(name) : await directory.getFileHandle(name);
      const original = await handle;
      if (original && !await candidate.isSameEntry(original)) return false;
      if (!original && file) {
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

function outputName(directory, number = 1) {
  const prefix = 'FILEst - ';
  const suffix = number === 1 ? '.txt' : ` (${number}).txt`;
  const maxLength = 255 - prefix.length - suffix.length;
  const folder = directory.name.slice(0, maxLength).replace(/[\uD800-\uDBFF]$/, '');
  return `${prefix}${folder}${suffix}`;
}

async function availableName(directory) {
  for (let number = 1; ; number++) {
    const name = outputName(directory, number);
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
  if (!batch || busy || batch.saved || !ui['create-txt'].checked || !canChooseFolder) return;

  const current = batch;
  busy = true;
  render();
  try {
    let directory = current.directory;
    if (directory) {
      showStatus('Autorizza il salvataggio nella cartella di origine.');
      if (await directory.requestPermission({ mode: 'readwrite' }) !== 'granted') {
        showStatus('Autorizza la scrittura oppure usa Scarica TXT.', 'error');
        return;
      }
    } else {
      showStatus('Scegli la cartella di origine degli elementi aggiunti.');
      directory = await window.showDirectoryPicker({ id: 'filest-source', mode: 'readwrite' });
      if (!await directoryContainsEntries(directory, current.entries)) {
        showStatus('Scegli la cartella che contiene tutti gli elementi. Nel browser lavora con una cartella di origine per volta.', 'error');
        return;
      }
      current.directory = directory;
    }
    const name = await availableName(directory);
    const output = await directory.getFileHandle(name, { create: true });
    await writeList(output, txtBlob(current.text));
    current.saved = true;
    showStatus(`Salvato ${name}.`);
  } catch (error) {
    if (error.name === 'AbortError') {
      showStatus('Scelta della cartella annullata.');
    } else {
      showStatus('Impossibile salvare nella cartella. Verifica i permessi e riprova.', 'error');
    }
  } finally {
    busy = false;
    render();
    (current.saved ? ui['copy-list'] : ui['save-list']).focus({ preventScroll: true });
  }
}

const picker = ui['entry-picker'];
let pickerPath = [];
let pickerRows = [];
let pickerLoad = 0;

function updatePickerSelection() {
  const count = pickerRows.filter(({ check }) => check.checked).length;
  ui['picker-add'].disabled = count === 0;
  ui['picker-all'].textContent = count === pickerRows.length && count > 0 ? 'Deseleziona tutti' : 'Seleziona tutti';
  ui['picker-message'].textContent = count ? `${count} selezionati` : '';
}

async function folderEntries(directory) {
  const entries = [];
  for await (const handle of directory.values()) {
    entries.push({ handle, name: handle.name, kind: handle.kind });
  }
  return entries.sort((a, b) => a.name.localeCompare(b.name, 'it'));
}

async function showPickerFolder(path) {
  const load = ++pickerLoad;
  ui['picker-add'].disabled = ui['picker-all'].disabled = true;
  ui['picker-items'].inert = true;
  ui['picker-message'].textContent = 'Caricamento…';
  try {
    const entries = await folderEntries(path.at(-1));
    if (load !== pickerLoad || !picker.open) return;
    const sorted = [...entries.filter(entry => entry.kind === 'directory'), ...entries.filter(entry => entry.kind === 'file')];
    pickerPath = path;
    pickerRows = sorted.map(entry => {
      const row = document.createElement('div');
      row.className = 'picker-row';
      const label = document.createElement('label');
      const name = document.createElement('span');
      name.textContent = entry.name;
      const check = document.createElement('input');
      check.type = 'checkbox';
      check.addEventListener('change', updatePickerSelection);
      label.append(check, name);
      row.append(label);
      if (entry.kind === 'directory') {
        const open = document.createElement('button');
        open.className = 'text-button';
        open.type = 'button';
        open.textContent = 'Apri';
        open.setAttribute('aria-label', `Apri la cartella ${entry.name}`);
        open.addEventListener('click', () => void showPickerFolder([...path, entry.handle]));
        row.append(open);
      }
      return { row, check, entry };
    });
    ui['picker-items'].replaceChildren(...pickerRows.map(({ row }) => row));
    ui['picker-location'].textContent = path.map(directory => directory.name).join(' / ');
    ui['picker-up'].disabled = path.length <= 1;
    ui['picker-all'].disabled = !entries.length;
    if (entries.length) updatePickerSelection();
    else ui['picker-message'].textContent = 'La cartella è vuota.';
  } catch {
    if (load !== pickerLoad) return;
    ui['picker-all'].disabled = !pickerRows.length;
    updatePickerSelection();
    ui['picker-message'].textContent = 'Impossibile aprire questa cartella.';
  } finally {
    if (load === pickerLoad) ui['picker-items'].inert = false;
  }
}

async function chooseFolder(listContents) {
  if (busy) return;
  busy = true;
  render();
  let contents;
  let directory;
  try {
    directory = await window.showDirectoryPicker({ id: 'filest-source', mode: 'read' });
    if (listContents) {
      contents = await folderEntries(directory);
    } else {
      pickerPath = [];
      pickerRows = [];
      ui['picker-up'].disabled = true;
      ui['picker-location'].textContent = directory.name;
      ui['picker-items'].replaceChildren();
      picker.showModal();
      void showPickerFolder([directory]);
    }
  } catch (error) {
    if (error.name !== 'AbortError') showStatus('Impossibile aprire la cartella selezionata.', 'error');
  } finally {
    busy = false;
    render();
  }
  if (contents?.length) importEntries(contents, directory);
  else if (contents) {
    batch = null;
    ui['create-txt'].checked = false;
    render();
    showStatus('La cartella è vuota.');
  }
}

if (canChooseFolder) ui['list-folder'].hidden = false;
else ui['select-label'].textContent = 'Seleziona file';

ui['select-files'].addEventListener('click', () => {
  if (canChooseFolder) void chooseFolder(false);
  else ui['file-input'].click();
});
ui['list-folder'].addEventListener('click', () => void chooseFolder(true));
ui['picker-up'].addEventListener('click', () => void showPickerFolder(pickerPath.slice(0, -1)));
ui['picker-cancel'].addEventListener('click', () => picker.close());
ui['picker-all'].addEventListener('click', () => {
  const select = pickerRows.some(({ check }) => !check.checked);
  for (const { check } of pickerRows) check.checked = select;
  updatePickerSelection();
});
ui['picker-add'].addEventListener('click', () => {
  const selected = pickerRows.filter(({ check }) => check.checked).map(({ entry }) => entry);
  picker.close();
  importEntries(selected, pickerPath.at(-1));
});
picker.addEventListener('close', () => { pickerLoad++; });

ui['file-input'].addEventListener('change', () => {
  const entries = Array.from(ui['file-input'].files, file => ({ name: file.name, kind: 'file', file }));
  importEntries(entries);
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
  event.dataTransfer.dropEffect = dropZone.contains(event.target) && !busy ? 'copy' : 'none';
});

window.addEventListener('drop', event => {
  if (hasFiles(event)) event.preventDefault();
  dragDepth = 0;
  dropZone.classList.remove('dragging');
});

dropZone.addEventListener('dragenter', event => {
  if (!hasFiles(event) || busy) return;
  event.preventDefault();
  dragDepth++;
  dropZone.classList.add('dragging');
});

dropZone.addEventListener('dragleave', () => {
  dragDepth = Math.max(0, dragDepth - 1);
  if (!dragDepth) dropZone.classList.remove('dragging');
});

dropZone.addEventListener('drop', event => {
  if (!hasFiles(event) || busy) return;
  event.preventDefault();
  const items = Array.from(event.dataTransfer.items ?? []).filter(item => item.kind === 'file');
  const entries = [];
  if (items.length) {
    for (const item of items) {
      const entry = item.webkitGetAsEntry?.();
      const handle = item.getAsFileSystemHandle?.().catch(() => null);
      if (entry?.isDirectory) entries.push({ name: entry.name, kind: 'directory', handle });
      else {
        const file = item.getAsFile();
        if (file) entries.push({ name: file.name, kind: 'file', file, handle });
      }
    }
  } else {
    for (const file of event.dataTransfer.files) entries.push({ name: file.name, kind: 'file', file });
  }
  if (entries.length) importEntries(entries);
  else showStatus('Trascina o seleziona i file e le cartelle da elencare.', 'error');
});

ui['include-extensions'].checked = false;
ui['include-extensions'].addEventListener('change', () => {
  if (!batch) return;
  const text = formatList(batch.entries);
  if (text === batch.text) return;
  batch = { ...batch, text, saved: false };
  render();
  void copyBatch(batch);
});
ui['create-txt'].checked = false;
ui['create-txt'].addEventListener('change', () => {
  render();
  if (!ui['create-txt'].checked) return;
  if (canChooseFolder) void saveInFolder();
  else showStatus('Per avere il TXT, apri FILEst in Chrome o Edge.', 'error');
});
ui['save-list'].addEventListener('click', saveInFolder);
ui['copy-list'].addEventListener('click', () => { if (batch) void copyBatch(batch, true); });
ui['clear-list'].addEventListener('click', () => {
  batch = null;
  ui['create-txt'].checked = false;
  render();
  showStatus('');
  ui['select-files'].focus();
});

ui['download-list'].addEventListener('click', () => {
  if (!batch?.directory || !ui['create-txt'].checked) return;
  const url = URL.createObjectURL(txtBlob(batch.text));
  const link = document.createElement('a');
  link.href = url;
  link.download = outputName(batch.directory);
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
