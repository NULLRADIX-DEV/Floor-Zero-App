namespace FloorZero.Core.Guarding;

// What the CEO reads about a kind before he allows it for good
public static class KindSentences
{
    // Behind the bar stands what the heading leaves out
    private const string Unknown = "ein Programm starten|, von dem der Wächter nicht weiß, was es tut";

    private static readonly Dictionary<string, string> Sentences = new()
    {
        ["set-content"] = "Dateien schreiben| und überschreiben, auch vorhandene und außerhalb des Arbeitsordners",
        ["add-content"] = "Text an Dateien anhängen|, auch außerhalb des Arbeitsordners",
        ["clear-content"] = "den Inhalt von Dateien leeren",
        ["out-file"] = "Ausgaben in Dateien schreiben|, auch vorhandene überschreiben, auch außerhalb des Arbeitsordners",
        ["tee-object"] = "Ausgaben in Dateien schreiben| und weitergeben",
        ["export-csv"] = "Tabellen in Dateien schreiben",
        ["copy-item"] = "Dateien und Ordner kopieren|, auch über vorhandene und aus dem Arbeitsordner hinaus",
        ["move-item"] = "Dateien und Ordner verschieben|, auch über vorhandene und aus dem Arbeitsordner hinaus",
        ["rename-item"] = "Dateien und Ordner umbenennen",
        ["remove-item"] = "Dateien und Ordner löschen|, im Arbeitsordner und im Temp-Ordner, auch alle auf einmal",
        ["new-item"] = "Dateien, Ordner und Verknüpfungen anlegen",
        ["mkdir"] = "Ordner anlegen",
        ["push-location"] = "den Ordner wechseln| und sich den bisherigen merken",
        ["pop-location"] = "in den gemerkten Ordner zurückkehren",
        ["foreach-object"] = "für jeden Eintrag weitere Befehle ausführen",
        ["invoke-webrequest"] = "aus dem Internet laden| und Daten dorthin schicken",
        ["invoke-restmethod"] = "Dienste im Internet ansprechen| und Daten dorthin schicken",
        ["expand-archive"] = "Archive entpacken",
        ["compress-archive"] = "Dateien in ein Archiv packen",
        ["stop-process"] = "Programme beenden|, auch solche, die nicht zu dieser Sitzung gehören",
        ["stop-service"] = "Dienste des Rechners anhalten",
        ["start-service"] = "Dienste des Rechners starten",
        ["restart-service"] = "Dienste des Rechners neu starten",
        ["set-itemproperty"] = "Eigenschaften von Dateien und Ordnern ändern",
        ["set-clipboard"] = "die Zwischenablage überschreiben",
        ["curl"] = "aus dem Internet laden| und Daten dorthin schicken",
        ["wget"] = "aus dem Internet laden",
        ["scp"] = "Dateien von und zu anderen Rechnern kopieren",
        ["tar"] = "Archive packen und entpacken",
        ["rg"] = "Dateien durchsuchen",
        ["git add"] = "Änderungen für den nächsten Stand vormerken",
        ["git commit"] = "einen neuen Stand im Projektverlauf speichern",
        ["git push"] = "den eigenen Stand auf den Server des Projekts hochladen",
        ["git pull"] = "den Stand vom Server holen| und mit dem eigenen zusammenführen",
        ["git fetch"] = "Neues vom Server des Projekts holen",
        ["git clone"] = "ein ganzes Projekt von einem Server herunterladen",
        ["git branch"] = "Zweige anlegen|, umbenennen oder löschen",
        ["git switch"] = "den Zweig wechseln",
        ["git checkout"] = "den Zweig wechseln| oder Änderungen an Dateien verwerfen",
        ["git restore"] = "Änderungen an Dateien verwerfen",
        ["git reset"] = "den Stand zurücksetzen|, dabei können Änderungen verloren gehen",
        ["git clean"] = "neue Dateien löschen|, die noch nicht im Projektverlauf gespeichert sind, diese Arbeit ist dann weg",
        ["git merge"] = "Zweige zusammenführen",
        ["git rebase"] = "den eigenen Projektverlauf umschreiben",
        ["git revert"] = "einen früheren Stand rückgängig machen",
        ["git stash"] = "Änderungen beiseite legen| oder zurückholen",
        ["git tag"] = "Marken im Projektverlauf setzen| oder entfernen",
        ["git config"] = "die Einstellungen von Git ändern",
        ["git remote"] = "ändern, mit welchen Servern das Projekt verbunden ist",
        ["git rm"] = "Dateien aus dem Projekt löschen",
        ["git mv"] = "Dateien im Projekt verschieben",
        ["git init"] = "ein neues Git-Projekt anlegen",
        ["git worktree"] = "weitere Arbeitsordner des Projekts anlegen| oder entfernen",
        ["git cherry-pick"] = "einzelne Stände aus anderen Zweigen übernehmen",
        ["dotnet build"] = "das Programm bauen|, dabei kann Code aus dem Projekt laufen",
        ["dotnet test"] = "die Tests ausführen|, also Code aus dem Projekt",
        ["dotnet run"] = "das Programm aus dem Projekt starten",
        ["dotnet restore"] = "die Bibliotheken des Projekts aus dem Internet laden",
        ["dotnet publish"] = "das Programm zum Ausliefern bauen",
        ["dotnet add"] = "dem Projekt Bibliotheken oder Verweise hinzufügen",
        ["dotnet new"] = "neue Projekte und Dateien aus Vorlagen anlegen",
        ["dotnet format"] = "die Schreibweise der Quelldateien ändern",
        ["dotnet clean"] = "die gebauten Dateien entfernen",
        ["dotnet tool"] = "Werkzeuge aus dem Internet installieren|, ändern oder starten",
        ["dotnet nuget"] = "Bibliotheken verwalten| und veröffentlichen",
        ["dotnet ef"] = "die Datenbank oder ihren Bauplan ändern",
        ["npm install"] = "Pakete aus dem Internet installieren|, dabei kann ihr Code laufen",
        ["npm ci"] = "Pakete aus dem Internet installieren|, dabei kann ihr Code laufen",
        ["npm test"] = "die Tests ausführen|, also Code aus dem Projekt",
        ["npm run"] = "ein Skript des Projekts ausführen|, was es tut, sieht der Wächter nicht",
        ["npm publish"] = "das Paket für alle veröffentlichen",
        ["npm uninstall"] = "Pakete aus dem Projekt entfernen",
        ["pnpm install"] = "Pakete aus dem Internet installieren|, dabei kann ihr Code laufen",
        ["pnpm run"] = "ein Skript des Projekts ausführen|, was es tut, sieht der Wächter nicht",
        ["yarn install"] = "Pakete aus dem Internet installieren|, dabei kann ihr Code laufen",
        ["yarn run"] = "ein Skript des Projekts ausführen|, was es tut, sieht der Wächter nicht",
        ["docker build"] = "ein Container-Abbild bauen|, dabei läuft Code darin",
        ["docker run"] = "Programme in einem Container starten|, er kann auf Ordner dieses Rechners zugreifen",
        ["docker pull"] = "Container-Abbilder aus dem Internet laden",
        ["docker push"] = "Container-Abbilder ins Internet hochladen",
        ["docker stop"] = "Container anhalten",
        ["docker rm"] = "Container entfernen",
        ["docker compose up"] = "die Dienste des Projekts in Containern starten",
        ["docker compose down"] = "die Dienste des Projekts anhalten| und ihre Container entfernen",
        ["docker compose build"] = "die Container-Abbilder des Projekts bauen",
        ["docker compose run"] = "einen Dienst des Projekts in einem neuen Container starten",
        ["gh pr create"] = "auf GitHub eine Anfrage zum Übernehmen anlegen",
        ["gh pr comment"] = "auf GitHub einen Kommentar zu einer Anfrage schreiben",
        ["gh pr checkout"] = "den Zweig einer Anfrage von GitHub holen",
        ["gh issue create"] = "auf GitHub einen neuen Eintrag anlegen",
        ["gh issue comment"] = "auf GitHub einen Kommentar schreiben",
        ["kubectl apply"] = "ändern, was auf dem Server-Verbund läuft",
        ["kubectl delete"] = "Dinge vom Server-Verbund entfernen",
    };

    public static IEnumerable<string> Kinds => Sentences.Keys;

    public static string Of(string kind) => Find(kind).Replace("|", string.Empty);

    public static string Short(string kind) => Find(kind).Split('|')[0];

    // "npm run build" is read as "npm run", a lone program name never covers its subcommands
    private static string Find(string kind)
    {
        for (var name = kind; ; name = name[..name.LastIndexOf(' ')])
        {
            if (Sentences.TryGetValue(name, out var sentence)) return sentence;
            if (name.Count(c => c == ' ') < 2) return Unknown;
        }
    }
}
