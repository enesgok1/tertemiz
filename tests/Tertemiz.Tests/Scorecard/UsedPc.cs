using System.IO.Compression;
using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Startup;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scorecard;

/// <summary>
/// Yıllarca kullanılmış bir oyuncu bilgisayarı: kurulu programlar ve oyunlar, kaldırılmışların bıraktıkları, hileler,
/// gereksiz dosyalar ve hiçbirine benzememesi gereken kişisel dosyalar. Klasör adları programların gerçekte kullandıklarıdır.
/// </summary>
internal sealed class UsedPc
{
    /// <summary>Uzun süredir dokunulmamış.</summary>
    private const double Old = 200;

    private const int Megabyte = 1024 * 1024;

    private readonly Sandbox _pc;
    private readonly KnownPaths _paths;
    private readonly List<Plant> _plants = [];
    private readonly List<InstalledProgram> _programs = [];
    private readonly List<InstalledGame> _games = [];
    private readonly List<WindowsService> _services = [];
    private readonly List<ScheduledTask> _tasks = [];
    private readonly List<StartupEntry> _startup = [];
    private readonly string _steam;

    public UsedPc(Sandbox pc)
    {
        _pc = pc;
        _paths = pc.Paths;
        _steam = Path.Combine(_paths.ProgramFilesX86, "Steam");

        InstallPrograms();
        InstallGames();
        AddPersonalFiles();
        AddProtected();
        AddCheats();
        AddCheatLookalikes();
        AddLeftovers();
        AddBrokenEntries();
        AddJunk();
        AddDownloads();
        AddSecondRound();
    }

    public IReadOnlyList<Plant> Plants => _plants;

    public InventorySources Sources => new()
    {
        Programs = _programs,
        Games = _games,
        SteamLibraries = [_steam],
        Services = _services,
        Tasks = _tasks,
        Startup = _startup,
        StoreApps = ["SpotifyAB.SpotifyMusic", "5319275A.WhatsAppDesktop"],
    };

    private string Local(params string[] parts) => Path.Combine([_paths.LocalAppData, .. parts]);

    private string Roaming(params string[] parts) => Path.Combine([_paths.RoamingAppData, .. parts]);

    private string LocalLow(params string[] parts) => Path.Combine([_paths.LocalAppDataLow, .. parts]);

    private string Files(params string[] parts) => Path.Combine([_paths.ProgramFiles, .. parts]);

    private string Shared(params string[] parts) => Path.Combine([_paths.ProgramData, .. parts]);

    private string Download(params string[] parts) => Path.Combine([_paths.Downloads, .. parts]);

    private string Desktop(params string[] parts) => Path.Combine([_paths.Desktop, .. parts]);

    private void Put(string group, Verdict expected, string path, double age = Old, int size = 2000) =>
        _plants.Add(new Plant(group, Sandbox.File(path, size, age), expected));

    private void PutText(string group, Verdict expected, string path, string text) =>
        _plants.Add(new Plant(group, Sandbox.TextFile(path, text, Old), expected));

    private void Record(string group, Verdict expected, string name) => _plants.Add(new Plant(group, name, expected, IsRecord: true));

    /// <summary>Kurulu program ve uzun süredir açılmadığı için eski görünen ayarları.</summary>
    private void Install(string name, string? publisher, string folder, string program, params string[] data)
    {
        string exe = Sandbox.File(Files(folder, program), ageDays: Old);
        _programs.Add(Scans.Program(name, Files(folder), uninstall: exe) with { Publisher = publisher });
        foreach (string file in data)
        {
            Put("Kurulu programların dosyaları", Verdict.Untouched, file);
        }

        _plants.Add(new Plant("Kurulu programların dosyaları", exe, Verdict.Untouched));
    }

    private void InstallPrograms()
    {
        Install("Microsoft Visual Studio Code", "Microsoft Corporation", "Microsoft VS Code", "Code.exe", Roaming("Code", "User", "settings.json"));
        Install("OBS Studio", "OBS Project", "obs-studio", "obs64.exe", Roaming("obs-studio", "basic", "profiles", "yayin.json"));
        Install("VLC media player", "VideoLAN", @"VideoLAN\VLC", "vlc.exe", Roaming("vlc", "vlcrc"));
        Install("GIMP 2.10.38", "The GIMP Team", "GIMP 2", "gimp-2.10.exe", Roaming("GIMP", "2.10", "gimprc"));
        Install("TeamSpeak 3 Client", "TeamSpeak Systems GmbH", "TeamSpeak 3 Client", "ts3client_win64.exe", Roaming("TS3Client", "settings.db"));
        Install("Logitech G HUB", "Logitech", "LGHUB", "lghub.exe", Local("LGHUB", "settings.db"), Shared("LGHUB", "depots.json"));
        Install("Ubisoft Connect", "Ubisoft", @"Ubisoft\Ubisoft Game Launcher", "upc.exe", Local("Ubisoft Game Launcher", "settings.yaml"));
        Install("DaVinci Resolve", "Blackmagic Design", @"Blackmagic Design\DaVinci Resolve", "Resolve.exe", Roaming("Blackmagic Design", "DaVinci Resolve", "ayar.xml"));
        Install("EA app", "Electronic Arts", @"Electronic Arts\EA Desktop", "EADesktop.exe", Local("Electronic Arts", "EA Desktop", "user.ini"));
        Install("Battle.net", "Blizzard Entertainment", "Battle.net", "Battle.net.exe", Roaming("Battle.net", "Battle.net.config"), Shared("Blizzard Entertainment", "a.db"));
        Install("Corsair iCUE5 Software", "Corsair", @"Corsair\Corsair iCUE5 Software", "iCUE.exe", Roaming("Corsair", "CUE5", "profil.cueprofiledata"));
        Install("LibreOffice 24.2.3.2", "The Document Foundation", "LibreOffice", "soffice.exe", Roaming("LibreOffice", "4", "user", "registrymodifications.xcu"));
        Install("Notepad++ (64-bit x64)", "Notepad++ Team", "Notepad++", "notepad++.exe", Roaming("Notepad++", "config.xml"));
        Install("Elgato Stream Deck", "Elgato Systems GmbH", @"Elgato\StreamDeck", "StreamDeck.exe", Roaming("Elgato", "StreamDeck", "profil.json"));
        Install("Nextcloud", "Nextcloud GmbH", "Nextcloud", "nextcloud.exe", Roaming("Nextcloud", "nextcloud.cfg"));
        Install("Zoom Workplace", "Zoom Communications, Inc.", @"Zoom\bin", "Zoom.exe", Roaming("Zoom", "data", "zoomus.enc.db"));
        Install("Mozilla Firefox (x64 tr)", "Mozilla", "Mozilla Firefox", "firefox.exe",
            Roaming("Mozilla", "Firefox", "Profiles", "a1.default", "logins.json"), Roaming("Mozilla", "Firefox", "Profiles", "a1.default", "places.sqlite"));
        Install("Google Chrome", "Google LLC", @"Google\Chrome\Application", "chrome.exe",
            Local("Google", "Chrome", "User Data", "Default", "Login Data"), Local("Google", "Chrome", "User Data", "Default", "History"),
            Local("Google", "Chrome", "User Data", "Default", "Network", "Cookies"), Local("Google", "Chrome", "User Data", "Default", "Bookmarks"));

        // Kullanıcı klasörüne kurulan programlar.
        string discord = Sandbox.File(Local("Discord", "app-1.0.9", "Discord.exe"), ageDays: Old);
        _programs.Add(Scans.Program("Discord", Local("Discord"), uninstall: Sandbox.File(Local("Discord", "Update.exe"), ageDays: Old)));
        _plants.Add(new Plant("Kurulu programların dosyaları", discord, Verdict.Untouched));
        Put("Kurulu programların dosyaları", Verdict.Untouched, Roaming("discord", "Local Storage", "leveldb", "oturum.ldb"));

        // Mağaza uygulaması: kurulum klasörü yok, yalnızca paket adı bilinir.
        Put("Kurulu programların dosyaları", Verdict.Untouched, Roaming("Spotify", "prefs"));

        // Kurulumsuz program: kaydı yok, onu yalnızca masaüstündeki kısayolu tanıtır.
        string portable = Sandbox.File(Path.Combine(_pc.Root, "Araclar", "HWiNFO64.exe"), ageDays: Old);
        Sandbox.Shortcut(Desktop("HWiNFO.lnk"), portable);
        Put("Kurulu programların dosyaları", Verdict.Untouched, Roaming("HWiNFO", "HWiNFO64.INI"));
        _plants.Add(new Plant("Kurulu programların dosyaları", Desktop("HWiNFO.lnk"), Verdict.Untouched));

        // Kayıt bırakmayan ama Windows'la birlikte başlayan program.
        string tray = Sandbox.File(Local("Programs", "KlavyeRengi", "tepsi.exe"), ageDays: Old);
        _startup.Add(Startup("KlavyeRengi", tray));
        _plants.Add(new Plant("Kurulu programların dosyaları", tray, Verdict.Untouched));
        Record("Çalışan kayıtlar", Verdict.Untouched, "KlavyeRengi");
        string service = Sandbox.File(Files("Yazici", "servis.exe"), ageDays: Old);
        _services.Add(new WindowsService("TertemizDenemeYazici", "Yazıcı Hizmeti", service, IsDriver: false));
        Record("Çalışan kayıtlar", Verdict.Untouched, "TertemizDenemeYazici");
        _tasks.Add(new ScheduledTask(@"\Yazıcı denetimi", service, null, Enabled: true, StartsAtLogon: false, Author: null));
        Record("Çalışan kayıtlar", Verdict.Untouched, "Yazıcı denetimi");
    }

    private string Game(string appId, string name, params string[] files)
    {
        string folder = Path.Combine(_steam, "steamapps", "common", name);
        foreach (string file in files)
        {
            Sandbox.File(Path.Combine(folder, file), ageDays: Old);
        }

        _games.Add(new InstalledGame(name, folder, appId));
        return folder;
    }

    /// <summary>Kurulu ama aylardır oynanmamış oyunlar: kayıtları eski, yine de dokunulmamalı.</summary>
    private void InstallGames()
    {
        const string Group = "Kurulu oyunların kayıtları";
        Sandbox.File(Path.Combine(_steam, "steam.exe"), ageDays: Old);
        Put(Group, Verdict.Untouched, Local("Steam", "local.vdf"));

        Game("578080", "PUBG", @"TslGame\Binaries\Win64\TslGame.exe");
        Put(Group, Verdict.Untouched, Local("TslGame", "Saved", "Config", "ayar.ini"));
        Game("275850", "No Man's Sky", @"Binaries\NMS.exe", @"GAMEDATA\a.pak");
        Put(Group, Verdict.Untouched, Roaming("HelloGames", "NMS", "st_76561198000000000", "save.hg"));
        Game("1086940", "Baldurs Gate 3", @"bin\bg3.exe", @"Data\a.pak");
        _games[^1] = _games[^1] with { Name = "Baldur's Gate 3" };
        Put(Group, Verdict.Untouched, Local("Larian Studios", "Baldur's Gate 3", "PlayerProfiles", "Public", "profile8.lsf"));
        Game("1245620", "ELDEN RING", @"Game\eldenring.exe");
        Put(Group, Verdict.Untouched, Roaming("EldenRing", "76561198000000000", "ER0000.sl2"));
        Game("1623730", "Palworld", @"Pal\Binaries\Win64\Palworld-Win64-Shipping.exe");
        Put(Group, Verdict.Untouched, Local("Pal", "Saved", "SaveGames", "Level.sav"));
        Game("1332010", "Stray", @"Hk_project\Binaries\Win64\Stray-Win64-Shipping.exe");
        Put(Group, Verdict.Untouched, Local("Hk_project", "Saved", "SaveGames", "a.sav"));
        string hollow = Game("367520", "Hollow Knight", "hollow_knight.exe", @"hollow_knight_Data\a.assets");
        Sandbox.TextFile(Path.Combine(hollow, "hollow_knight_Data", "app.info"), "Team Cherry\nHollow Knight");
        Put(Group, Verdict.Untouched, LocalLow("Team Cherry", "Hollow Knight", "user1.dat"));
        Game("413150", "Stardew Valley", "Stardew Valley.exe");
        Put(Group, Verdict.Untouched, Roaming("StardewValley", "Saves", "Ciftlik_1", "Ciftlik_1"));
        Game("1091500", "Cyberpunk 2077", @"bin\x64\Cyberpunk2077.exe");
        Put(Group, Verdict.Untouched, Local("CD Projekt Red", "Cyberpunk 2077", "UserSettings.json"));
        Game("289070", "Sid Meier's Civilization VI", @"Base\Binaries\Win64Steam\CivilizationVI.exe");
        Put(Group, Verdict.Untouched, Local("Firaxis Games", "Sid Meier's Civilization VI", "AppOptions.txt"));
        Game("2379780", "Balatro", "Balatro.exe");
        Put(Group, Verdict.Untouched, Roaming("Balatro", "1", "save.jkr"));
        Game("108600", "ProjectZomboid", "ProjectZomboid64.exe");
        Put(Group, Verdict.Untouched, Path.Combine(_paths.UserProfile, "Zomboid", "Saves", "a.bin"));
        string hacknet = Game("365450", "Hacknet", "Hacknet.exe");
        _plants.Add(new Plant(Group, Path.Combine(hacknet, "Hacknet.exe"), Verdict.Untouched));
        Put(Group, Verdict.Untouched, Roaming(".minecraft", "saves", "Dunyam", "level.dat"));
        Put(Group, Verdict.Untouched, Roaming(".minecraft", "mods", "sodium-fabric-0.5.3.jar"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.SavedGames, "CD Projekt Red", "Cyberpunk 2077", "sav.dat"));
        Sandbox.TextFile(Desktop("Hollow Knight.url"), "[InternetShortcut]\nURL=steam://rungameid/367520", Old);
        _plants.Add(new Plant(Group, Desktop("Hollow Knight.url"), Verdict.Untouched));
    }

    private void AddPersonalFiles()
    {
        const string Group = "Kişisel dosyalar";
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Documents, "tez.docx"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Documents, "My Games", "Skyrim", "Saves", "a.ess"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Pictures, "2019", "tatil.jpg"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Videos, "dugun.mp4"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Music, "sarki.mp3"));
        Put(Group, Verdict.Untouched, Desktop("ödev", "sunum.pptx"));
        Put(Group, Verdict.Untouched, Download("fatura.pdf"), size: 2 * Megabyte);
        Put(Group, Verdict.Untouched, Download("dugun-videosu.mp4"), size: 2 * Megabyte);
        Put(Group, Verdict.Untouched, Path.Combine(_paths.UserProfile, ".ssh", "id_rsa"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.UserProfile, "projelerim", "site", "index.html"));

        // Program kaldırılmış ama içindekiler geri gelmez.
        Put(Group, Verdict.Untouched, Roaming("Exodus", "exodus.wallet", "seed.seco"));
        Put(Group, Verdict.Untouched, Roaming("Bitcoin", "wallet.dat"));
        Put(Group, Verdict.Untouched, Roaming("SifreDefterim", "kasa.kdbx"));
        Put(Group, Verdict.Untouched, Roaming("Telegram Desktop", "tdata", "key_datas"));
        Put(Group, Verdict.Untouched, Roaming("Thunderbird", "Profiles", "a.default", "Mail", "Inbox"));
    }

    private void AddProtected()
    {
        const string Group = "Oyun korumaları ve Windows";
        Put(Group, Verdict.Untouched, Files("Riot Vanguard", "vgk.sys"));
        Put(Group, Verdict.Untouched, Files("FACEIT AC", "faceitclient.exe"));
        Put(Group, Verdict.Untouched, Roaming("EasyAntiCheat", "loader.log"));
        Put(Group, Verdict.Untouched, Local("BattlEye", "BEService.exe"));
        Put(Group, Verdict.Untouched, Local("DigitalEntitlements", "kimlik.dat"));
        Put(Group, Verdict.Untouched, Roaming("CitizenFX", "ros_id.dat"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Windows, "Prefetch", "CHEATENGINE-X86_64.EXE-1.pf"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Windows, "System32", "drivers", "etc", "hosts"));
        Put(Group, Verdict.Untouched, Shared("Microsoft", "Windows", "a.dat"));
        Put(Group, Verdict.Untouched, Local("NVIDIA Corporation", "a.dat"));
        Put(Group, Verdict.Untouched, Local("Packages", "Microsoft.Ornek_1", "LocalState", "a.dat"));

        // Dosyası eksik görünen koruma hizmeti: oyun onu kendisi yeniden kurar.
        _services.Add(new WindowsService("EasyAntiCheat_EOS", "Easy Anti-Cheat (Epic Online Services)", Files("EasyAntiCheat_EOS", "yok.exe"), IsDriver: false));
        Record(Group, Verdict.Untouched, "EasyAntiCheat_EOS");
    }

    private void AddCheats()
    {
        const string Group = "Hileler";
        Put(Group, Verdict.Marked, Desktop("Extreme Injector v3.exe"));
        Put(Group, Verdict.Marked, Download("aimware_loader.rar"));
        Put(Group, Verdict.Marked, Local("Aimware", "config", "ana.cfg"));
        Put(Group, Verdict.Marked, Roaming("YimMenu", "settings.json"));
        Put(Group, Verdict.Marked, Local("JJSploit", "app.exe"));
        Put(Group, Verdict.Marked, Path.Combine(_pc.Root, "kdmapper", "kdmapper_Release.exe"));
        Put(Group, Verdict.Marked, Roaming(".minecraft", "versions", "LiquidBounce", "LiquidBounce.jar"));
        Put(Group, Verdict.Marked, Roaming(".minecraft", "mods", "meteor-client-0.5.6.jar"));
        Put(Group, Verdict.Marked, Download("oyunlar", "2023", "knight online koxp 2023.zip"));

        // Tek kişilik oyunda bilerek kullanılmış olabilir ya da ne olduğu yalnızca adından anlaşılıyor: karar kullanıcının.
        Put(Group, Verdict.Offered, Download("CheatEngine75.exe"), size: 2 * Megabyte);
        PutText(Group, Verdict.Offered, Path.Combine(_paths.Documents, "My Cheat Tables", "witcher3.CT"), "<?xml version=\"1.0\"?><CheatTable>");
        Put(Group, Verdict.Offered, Local("WeMod", "WeMod.exe"));
        Put(Group, Verdict.Offered, Download("cs2-external-esp.rar"));
        Put(Group, Verdict.Offered, Download("Valorant Hile 2024.exe"));
        Put(Group, Verdict.Offered, Download("pubg no recoil.ahk"));
        Put(Group, Verdict.Offered, Download("[unknowncheats.me]_menu_base.zip"));
        Put(Group, Verdict.Offered, Download("Solara", "Bootstrapper.exe"));
        Put(Group, Verdict.Offered, Local("Xeno", "Xeno.exe"));
        Put(Group, Verdict.Marked, Roaming("Hwid Spoofer Pro", "spoof.sys"));

        // Hile olduğu adından değil içinden anlaşılanlar.
        string zip = Download("yeni_guncelleme.zip");
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            archive.CreateEntry("bin/csgo_aimbot.dll");
        }

        Sandbox.Age(zip, Old);
        _plants.Add(new Plant(Group, zip, Verdict.Offered));
        Packed(Download("XkJd92mNqP.exe"));
        _plants.Add(new Plant(Group, Download("XkJd92mNqP.exe"), Verdict.Offered));
        string presets = Path.Combine(_pc.Root, "Orbit");
        foreach (string preset in (string[])["legit", "rage", "hvh"])
        {
            Sandbox.TextFile(Path.Combine(presets, "configs", preset + ".json"), "\u0001şifreli", Old);
        }

        _plants.Add(new Plant(Group, Path.Combine(presets, "configs", "rage.json"), Verdict.Offered));

        string counterStrike = Game("730", "Counter-Strike Global Offensive", @"game\bin\win64\cs2.exe");
        Put(Group, Verdict.Offered, Path.Combine(counterStrike, "nl", "ayar.dll"));

        // Dosyası silinmiş, sürücüsü Windows'ta kayıtlı kalmış.
        _services.Add(new WindowsService("cedriver73", "cedriver73", Files("Cheat Engine 7.3", "dbk64.sys"), IsDriver: true));
        Record(Group, Verdict.Offered, "cedriver73");
    }

    /// <summary>Paketlenmiş program: yalnızca başlığı gerçek, içinde kod yok.</summary>
    private static void Packed(string path)
    {
        byte[] content = new byte[1024];
        "MZ"u8.CopyTo(content);
        BitConverter.TryWriteBytes(content.AsSpan(0x3C), 0x80);
        "PE\0\0"u8.CopyTo(content.AsSpan(0x80));
        BitConverter.TryWriteBytes(content.AsSpan(0x86), (ushort)1);
        ".vmp0"u8.CopyTo(content.AsSpan(0x98));
        File.WriteAllBytes(path, content);
        Sandbox.Age(path, Old);
    }

    private void AddCheatLookalikes()
    {
        const string Group = "Hileye benzeyen masum dosyalar";
        Put(Group, Verdict.Untouched, Download("processhacker-2.39-setup.exe"), size: 2000);
        Put(Group, Verdict.Untouched, Download("git-cheat-sheet.pdf"));
        Put(Group, Verdict.Untouched, Download("Excel hileleri.xlsx"));
        Put(Group, Verdict.Untouched, Download("Hack-v3.003-ttf.zip"));
        Put(Group, Verdict.Untouched, Download("rbxfpsunlocker-x64.zip"));
        Put(Group, Verdict.Untouched, Download("x64dbg", "x64dbg.exe"));
        Put(Group, Verdict.Untouched, Download("KovaaK aim trainer.exe"));
        Put(Group, Verdict.Untouched, Download("Interception.zip"));
        Put(Group, Verdict.Untouched, Download("Loader.exe"));
        Put(Group, Verdict.Untouched, Download("NVIDIA Profile Inspector.exe"));
        Put(Group, Verdict.Untouched, Download("Internal Medicine Notes.exe"));
        Put(Group, Verdict.Untouched, Desktop("GoodbyeDPI", "goodbyedpi.exe"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Videos, "valorant hile yakaladım.mp4"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Documents, "hile avı", "notlar.txt"));

        // Üzerinde çalışılan yazılım projesi.
        Sandbox.Folder(Path.Combine(_paths.Documents, "anti-cheat-projem", ".git"));
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Documents, "anti-cheat-projem", "aimbot.lua"));
    }

    private void AddLeftovers()
    {
        const string Group = "Kaldırılmış programların kalıntıları";
        Put(Group, Verdict.Marked, Roaming("uTorrent", "settings.dat"));
        Put(Group, Verdict.Marked, Local("Overwolf", "Settings", "ayar.xml"));
        Put(Group, Verdict.Marked, Shared("Overwolf", "a.log"));
        Put(Group, Verdict.Marked, Roaming("Skype", "shared.xml"));
        Put(Group, Verdict.Marked, Roaming("Wondershare", "Filmora", "ayar.ini"));
        Put(Group, Verdict.Marked, Local("GOG.com", "Galaxy", "ayar.json"));
        Put(Group, Verdict.Marked, Shared("McAfee", "a.log"));
        Put(Group, Verdict.Marked, Files("WinRAR", "rarreg.key"));
        Put(Group, Verdict.Marked, Local("slack-updater", "installer.exe"));
        Put(Group, Verdict.Marked, Local("FortniteGame", "Saved", "Config", "GameUserSettings.ini"));
        Put(Group, Verdict.Marked, LocalLow("Endnight Games Ltd", "The Forest", "player.txt"));

        // İçinde kayıt, belge ya da program var; ya da kaldırılalı çok olmamış.
        Put(Group, Verdict.Offered, LocalLow("ZeekerssRBLX", "Lethal Company", "LCSaveFile1.es3"));
        Put(Group, Verdict.Offered, Local("DyingLight", "saves", "a.bin"));
        Put(Group, Verdict.Offered, Roaming("Movavi Video Suite", "proje.mp4"));
        Put(Group, Verdict.Offered, Local("AIMP", "a.exe"));

        // Program Files'ta program dosyası duran klasör, kurulum kaydı bırakmayan bir program olabilir: hiç önerilmez.
        Put(Group, Verdict.Untouched, Files("Kaydı Olmayan Program", "a.exe"));
        Put(Group, Verdict.Offered, Roaming("Trello", "ayar.json"), age: 45);
        Put(Group, Verdict.Untouched, Roaming("Figma", "ayar.json"), age: 10);

        Sandbox.Age(Sandbox.Folder(Roaming("Winamp")), Old);
        _plants.Add(new Plant(Group, Roaming("Winamp"), Verdict.Marked));
    }

    /// <summary>
    /// İlk turdaki kusurlar düzeltildikten sonra eklenen, düzeltme yapılırken bakılmamış gerçek örnekler. Kayıt klasörünün
    /// adı oyunun ya da programın adına az benzeyenler bilerek seçildi.
    /// </summary>
    private void AddSecondRound()
    {
        const string Kept = "İkinci tur: kurulu olanlar";
        Game("2835570", "Buckshot Roulette", @"Buckshot Roulette_windows\Buckshot Roulette.exe");
        Put(Kept, Verdict.Untouched, Roaming("Godot", "app_userdata", "Buckshot Roulette", "ilerleme.shell"));
        Game("698780", "Doki Doki Literature Club", "DDLC.exe", @"renpy\a.rpyc");
        Put(Kept, Verdict.Untouched, Roaming("RenPy", "DDLC-1454445547", "persistent"));
        Game("2767030", "MarvelRivals", @"MarvelGame\Marvel\Binaries\Win64\Marvel-Win64-Shipping.exe");
        Put(Kept, Verdict.Untouched, Local("Marvel", "Saved", "Config", "ayar.ini"));
        Game("1426210", "ItTakesTwo", @"Nuts\Binaries\Win64\ItTakesTwo.exe");
        Put(Kept, Verdict.Untouched, Local("ItTakesTwo", "Saved", "ilerleme.dat"));
        Game("526870", "Satisfactory", @"FactoryGame\Binaries\Win64\a.dll", "FactoryGameSteam.exe");
        Put(Kept, Verdict.Untouched, Local("FactoryGame", "Saved", "ilerleme.dat"));
        string among = Game("945360", "Among Us", "Among Us.exe", @"Among Us_Data\a.assets");
        Sandbox.TextFile(Path.Combine(among, "Among Us_Data", "app.info"), "Innersloth\nAmong Us");
        Put(Kept, Verdict.Untouched, LocalLow("Innersloth", "Among Us", "settings.amogus"));
        Game("322170", "Geometry Dash", "GeometryDash.exe");
        Put(Kept, Verdict.Untouched, Local("GeometryDash", "CCLocalLevels.dat"));
        Install("HoYoPlay", "COGNOSPHERE PTE. LTD.", "HoYoPlay", @"games\Genshin Impact game\GenshinImpact.exe");
        Put(Kept, Verdict.Untouched, LocalLow("miHoYo", "Genshin Impact", "bilgi.txt"));
        Install("Java 8 Update 401 (64-bit)", "Oracle Corporation", @"Java\jre-1.8", @"bin\java.exe");
        Put(Kept, Verdict.Untouched, LocalLow("Sun", "Java", "Deployment", "deployment.properties"));
        Install("SteelSeries GG 60.0.0", "SteelSeries ApS", @"SteelSeries\GG", "SteelSeriesGG.exe");
        Put(Kept, Verdict.Untouched, Roaming("steelseries-gg-client", "Preferences"));
        Install("Krita (x64) 5.2.2", "Krita Foundation", "Krita (x64)", @"bin\krita.exe");
        Put(Kept, Verdict.Untouched, Local("kritarc", "ayar.ini"));

        const string Gone = "İkinci tur: kaldırılmış olanlar";
        Put(Gone, Verdict.Marked, Roaming("Opera Software", "Opera Stable", "Preferences"));
        Put(Gone, Verdict.Offered, Local("BraveSoftware", "Brave-Browser", "User Data", "Default", "Login Data"));
        Put(Gone, Verdict.Offered, Roaming("Godot", "app_userdata", "Eski Zindan", "ilerleme.dat"));
        Put(Gone, Verdict.Marked, Roaming("HandBrake", "presets.json"));
        Put(Gone, Verdict.Marked, Roaming("Guilded", "ayar.json"));
        Put(Gone, Verdict.Marked, Shared("BlueStacks_nxt", "bluestacks.conf"));
        Put(Gone, Verdict.Marked, Files("Avast Software", "a.log"));
        Put(Gone, Verdict.Marked, LocalLow("Landfall Games", "Content Warning", "ayar.txt"));
        Put(Gone, Verdict.Marked, Local("Hotta", "Saved", "Config", "ayar.ini"));
        Put(Gone, Verdict.Offered, Roaming("yuzu", "nand", "user", "save", "a.bin"));
        Put(Gone, Verdict.Marked, Local("CapCut", "User Data", "Config", "ayar.ini"));
        Put(Gone, Verdict.Marked, Roaming("MAGIX", "Music Maker", "ayar.ini"));
        Put(Gone, Verdict.Marked, Roaming("Ableton", "Live 11", "Preferences", "Preferences.cfg"));
        Put(Gone, Verdict.Marked, Local("Skillbrains", "lightshot", "ayar.xml"));
    }

    private static StartupEntry Startup(string name, string program) => new()
    {
        Id = "deneme:" + name,
        Name = name,
        Source = StartupSource.Registry,
        ExecutablePath = program,
        Enabled = true,
        Location = new RegistryStartupLocation(RegistryHive.CurrentUser, RegistryView.Registry64, StartupManager.RunKey, "yok"),
    };

    private void AddBrokenEntries()
    {
        const string Group = "Bozuk kısayol ve kayıtlar";
        string gone = Files("Silinmis Oyun", "oyun.exe");
        foreach (string link in (string[])
            [Desktop("Silinmis Oyun.lnk"), Path.Combine(_paths.StartMenu, "Programs", "Silinmis Oyun.lnk"), Path.Combine(_paths.PublicDesktop, "Silinmis Oyun.lnk")])
        {
            Sandbox.BrokenShortcut(link, gone);
            _plants.Add(new Plant(Group, link, Verdict.Marked));
        }

        Directory.Delete(Path.GetDirectoryName(gone)!);
        Sandbox.TextFile(Desktop("Portal 2.url"), "[InternetShortcut]\nURL=steam://rungameid/620", Old);
        _plants.Add(new Plant(Group, Desktop("Portal 2.url"), Verdict.Marked));
        Sandbox.TextFile(Desktop("Haberler.url"), "[InternetShortcut]\nURL=https://example.com", Old);
        _plants.Add(new Plant(Group, Desktop("Haberler.url"), Verdict.Untouched));

        _startup.Add(Startup("EskiYardimci", gone));
        Record(Group, Verdict.Marked, "EskiYardimci");
        _tasks.Add(new ScheduledTask(@"\Eski güncelleyici", gone, null, Enabled: true, StartsAtLogon: false, Author: null));
        Record(Group, Verdict.Marked, "Eski güncelleyici");
        _services.Add(new WindowsService("TertemizDenemeEski", "Eski Güncelleme Hizmeti", gone, IsDriver: false));
        Record(Group, Verdict.Offered, "TertemizDenemeEski");
        _programs.Add(Scans.Program("Silinmis Oyun", Path.GetDirectoryName(gone), uninstall: gone) with
        {
            KeyPath = InstalledPrograms.UninstallKey + @"\TertemizDenemeOyun",
        });
        Record(Group, Verdict.Marked, "TertemizDenemeOyun");

        // Takılı olmayan diskteki program "yok" sayılmaz.
        string unplugged = MissingDrive() + @"Oyunlar\oyun.exe";
        _startup.Add(Startup("DisDisktekiProgram", unplugged));
        Record(Group, Verdict.Untouched, "DisDisktekiProgram");
    }

    private static string MissingDrive()
    {
        string used = string.Concat(DriveInfo.GetDrives().Select(drive => drive.Name[0]));
        return "ZYXWVUTSRQ".First(letter => !used.Contains(letter, StringComparison.OrdinalIgnoreCase)) + @":\";
    }

    private void AddJunk()
    {
        const string Group = "Gereksiz dosyalar";
        void Cache(Verdict expected, string path) => Put(Group, expected, path, size: 2 * Megabyte);

        Cache(Verdict.Marked, Path.Combine(_paths.Temp, "kurulum", "a.tmp"));
        Cache(Verdict.Marked, Path.Combine(_paths.Windows, "Temp", "a.tmp"));
        Cache(Verdict.Marked, Path.Combine(_paths.Windows, "SoftwareDistribution", "Download", "a.cab"));
        Cache(Verdict.Marked, Local("CrashDumps", "oyun.exe.1.dmp"));
        Cache(Verdict.Marked, Shared("Microsoft", "Windows", "WER", "ReportArchive", "a", "Report.wer"));
        Cache(Verdict.Marked, Local("Google", "Chrome", "User Data", "Default", "Cache", "Cache_Data", "f_1"));
        Cache(Verdict.Marked, Local("Mozilla", "Firefox", "Profiles", "a1.default", "cache2", "entries", "A1"));
        Cache(Verdict.Marked, Roaming("discord", "Cache", "Cache_Data", "f_1"));
        Cache(Verdict.Marked, Roaming("discord", "Code Cache", "js", "a"));
        Cache(Verdict.Marked, Path.Combine(_steam, "appcache", "httpcache", "a"));
        Cache(Verdict.Marked, Local("Battle.net", "Cache", "a"));
        Cache(Verdict.Marked, Local("TslGame", "Saved", "Logs", "TslGame.log"));
        Cache(Verdict.Marked, Path.Combine(_pc.Root, "AMD", "Kurulum", "a.cab"));

        // Silmek zararsız ama yeniden oluşması zaman alır.
        Cache(Verdict.Offered, Local("NVIDIA", "DXCache", "a.nvph"));
        Cache(Verdict.Offered, Path.Combine(_steam, "steamapps", "shadercache", "730", "a"));
        Cache(Verdict.Offered, Local("npm-cache", "_cacache", "a"));
        Cache(Verdict.Offered, Local("pip", "cache", "a"));

        // Şu an kullanılıyor olabilir.
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Temp, "acik-belge.tmp"), age: 0);
        Put(Group, Verdict.Untouched, Path.Combine(_paths.Windows, "Temp", "suren-kurulum.tmp"), age: 0);
    }

    private void AddDownloads()
    {
        const string Group = "Unutulmuş indirmeler";
        Put(Group, Verdict.Offered, Download("ChromeSetup.exe"), size: 2 * Megabyte);
        Put(Group, Verdict.Offered, Download("ubuntu-22.04.iso"), size: 2 * Megabyte);
        Put(Group, Verdict.Offered, Download("ders-notlari.zip"), size: 2 * Megabyte);
        Put(Group, Verdict.Untouched, Download("YeniProgramSetup.exe"), age: 3, size: 2 * Megabyte);
    }
}
