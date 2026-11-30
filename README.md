# FILEst

FILEst mette i nomi di file e cartelle negli appunti, uno per riga. Il TXT è facoltativo. Tutto viene elaborato sul dispositivo.

## Windows, anche senza connessione

Apri `FILEst.exe`. Se hai scaricato `FILEst-Windows.zip`, estrailo prima.

Trascina file e cartelle nel riquadro a sinistra oppure cliccalo per sceglierli nella vista di Esplora file di Windows. Puoi selezionare file e cartelle insieme tenendo premuto **Ctrl**. Per elencare una cartella, incolla il percorso nel campo dedicato. Se scrivi il percorso a mano, premi **Invio**. Sono inclusi i file e i nomi delle sottocartelle presenti al primo livello.

I nomi sono subito pronti per **Ctrl+V**. Premi **Crea file TXT** per salvare l’elenco nella cartella di origine, ad esempio `FILEst - App.txt`. Se trascini elementi da più cartelle, ciascuna riceve il suo TXT. Se il nome esiste già, il nuovo TXT viene numerato.

## Nel browser

Apri FILEst in Chrome o Edge. Trascina file e cartelle oppure scegli una cartella con **Elenca cartella**. Quando premi **Crea file TXT**, il browser ti chiede di autorizzare il salvataggio.

Dopo la prima visita online, l’app web memorizza i file per funzionare offline. Il browser può anche proporne l’installazione.

## Come vengono trattate le estensioni

Spunta **Includi le estensioni dei file** per riportare i nomi completi dei file nell’elenco, negli appunti e nel TXT. La spunta parte vuota. I nomi delle cartelle restano identici con entrambe le impostazioni.

Il separatore è l’ultimo punto prima di un’estensione ordinaria. I punti precedenti restano nel nome. Alcune estensioni composte, come `.tar.gz`, vengono rimosse insieme. I nomi senza suffisso, i file nascosti come `.gitignore` e i suffissi solo numerici come `.02` sono conservati.

`PRJ.110_Relazione tecnica e di calcolo.pdf` → `PRJ.110_Relazione tecnica e di calcolo`

## Sorgenti e pubblicazione

Il sito statico si trova in `docs/`. Per GitHub Pages, nelle impostazioni del repository scegli **Deploy from a branch**, `main` e `/docs`.

Per ricompilare il programma Windows, il logo e l’archivio scaricabile, esegui `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1` da questa cartella. Lo script usa il compilatore .NET Framework di Windows.
