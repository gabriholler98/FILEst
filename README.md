# FILEst

FILEst mette i nomi di file e cartelle negli appunti, uno per riga. Il TXT è facoltativo. Tutto viene elaborato sul dispositivo.

## Windows, anche senza connessione

Apri `FILEst.exe`. Se hai scaricato `FILEst-Windows.zip`, estrailo prima.

Trascina file e cartelle nella finestra oppure premi **Seleziona file e cartelle**. Ogni cartella selezionata compare con il suo nome completo. Per elencarne il contenuto, incolla il percorso nel campo **Percorso della cartella** e premi **Elenca contenuto** o **Invio**. L’elenco include i file e i nomi delle sottocartelle presenti direttamente a quel livello.

I nomi sono subito pronti per **Ctrl+V**. Spunta **Crea anche il file TXT** per scrivere l’elenco nella cartella di origine, ad esempio `FILEst - App.txt`. Puoi spuntarla anche dopo aver ottenuto l’elenco. Se trascini elementi da più cartelle, ciascuna riceve il suo TXT. Se il nome esiste già, il nuovo TXT viene numerato.

## Nel browser

Apri FILEst in Chrome o Edge. Puoi trascinare file e cartelle o sceglierli dopo aver autorizzato l’accesso alla cartella di origine. **Elenca il contenuto di una cartella** mostra i file e le sottocartelle presenti al primo livello della cartella scelta. Per creare il TXT spunta **Crea anche il file TXT**, premi **Salva nella cartella** e autorizza la scrittura. Quando conosce la cartella, FILEst mostra anche **Scarica TXT**.

Dopo la prima visita online, l’app web memorizza i file per funzionare offline. Il browser può anche proporne l’installazione.

## Come vengono trattate le estensioni

Spunta **Includi le estensioni dei file** per riportare i nomi completi dei file nell’elenco, negli appunti e nel TXT. La spunta parte vuota. I nomi delle cartelle restano identici con entrambe le impostazioni.

Il separatore è l’ultimo punto prima di un’estensione ordinaria. I punti precedenti restano nel nome. Alcune estensioni composte, come `.tar.gz`, vengono rimosse insieme. I nomi senza suffisso, i file nascosti come `.gitignore` e i suffissi solo numerici come `.02` sono conservati.

`PRJ.110_Relazione tecnica e di calcolo.pdf` → `PRJ.110_Relazione tecnica e di calcolo`

## Sorgenti e pubblicazione

Il sito statico si trova in `docs/`. Per GitHub Pages, nelle impostazioni del repository scegli **Deploy from a branch**, `main` e `/docs`.

Per ricompilare il programma Windows, il logo e l’archivio scaricabile, esegui `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1` da questa cartella. Lo script usa il compilatore .NET Framework di Windows.
