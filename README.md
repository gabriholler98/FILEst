# FILEst

FILEst crea un elenco di nomi senza estensione, uno per riga, e lo copia negli appunti. I file e l’elenco vengono elaborati sul dispositivo.

## Windows, anche senza connessione

Apri `FILEst.exe`. Se hai scaricato `FILEst-Windows.zip`, estrailo prima.

Trascina i file nella finestra oppure premi **Seleziona file**. FILEst salva il TXT nella cartella di origine e copia i nomi per **Ctrl+V**. Se trascini file da più cartelle, ciascuna riceve il suo elenco e negli appunti finiscono tutti i nomi. Se esiste già un `FILEst.txt`, il nuovo elenco viene numerato.

## Nel browser

Apri FILEst in Chrome o Edge. Seleziona o trascina i file della stessa cartella, poi fai clic su **Salva nella cartella**, scegli la cartella di origine e autorizza il salvataggio. **Copia** e **Scarica TXT** sono disponibili anche quando il browser limita gli appunti o l’accesso alle cartelle.

Dopo la prima visita online, l’app web memorizza i file per funzionare offline. Il browser può anche proporne l’installazione.

## Come vengono trattate le estensioni

Il separatore è l’ultimo punto prima di un’estensione ordinaria. I punti precedenti restano nel nome. Alcune estensioni composte, come `.tar.gz`, vengono rimosse insieme. I nomi senza suffisso, i file nascosti come `.gitignore` e i suffissi solo numerici come `.02` sono conservati.

`PRJ.110_Relazione tecnica e di calcolo.pdf` → `PRJ.110_Relazione tecnica e di calcolo`

## Sorgenti e pubblicazione

Il sito statico si trova in `docs/`. Per GitHub Pages, nelle impostazioni del repository scegli **Deploy from a branch**, `main` e `/docs`.

Per ricompilare il programma Windows, il logo e l’archivio scaricabile, esegui `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1` da questa cartella. Lo script usa il compilatore .NET Framework di Windows.
