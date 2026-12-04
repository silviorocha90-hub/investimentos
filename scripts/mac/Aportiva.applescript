on run
    set launcherFile to ((path to resource "iniciador.txt") as alias)
    set launcherPath to read launcherFile as «class utf8»
    tell application "Terminal"
        activate
        do script ("/bin/bash " & quoted form of launcherPath)
    end tell
end run
