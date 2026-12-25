using Tertemiz.Core.Files;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Space;

/// <summary>
/// Bir diskin yer haritasını çıkarır: hangi klasör diskte ne kadar yer kaplıyor. Yalnızca okur. Bağlantıların içine girmez;
/// yalnızca bulutta duran dosya yer kaplamadığı için sıfır sayılır.
/// </summary>
public static class SpaceMapper
{
    /// <summary>Bundan küçük klasör ve dosyalar tek tek gösterilmez, bulundukları klasörün toplamında kalır.</summary>
    public const long MinimumBytes = 10 * 1024 * 1024;

    private const string Activity = "Klasörler ölçülüyor";

    /// <summary>Aynı dosyanın adları aranırken milyonlarca kayıt birden sıralanmaz; kimliğine göre bu kadar parçada bakılır.</summary>
    private const int Shards = 16;

    /// <exception cref="IOException">Diskin kökü okunamadı.</exception>
    public static SpaceMap Read(
        KnownPaths paths, DriveUsage drive, IProgress<SearchProgress>? progress, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(drive);

        // Windows dosyalarının çoğunun bir adı da bileşen deposundadır; asıl yerinde sayılsınlar ki depo olduğundan büyük görünmesin.
        string componentStore = Path.Combine(paths.Windows, "WinSxS");
        var ticker = new FileTicker(progress, Activity, drive.UsedBytes);
        var root = new Node(drive.Name, null, isStore: false);
        IReadOnlyCollection<Collector> collectors = FolderCrawler.CrawlFolders<Pending, Collector>(
            [new Pending(root, drive.Name + '\\')],
            (folder, collector, children) => ReadFolder(folder, collector, children, componentStore, ticker),
            cancellation);
        if (root.IsUnreadable)
        {
            throw new IOException($"{drive.Name} okunamadı.");
        }

        CountFiles(collectors, cancellation);
        SpaceFolder folder = Fold(root, out int unreadable);
        return new SpaceMap(drive, folder, unreadable, DateTime.Now);
    }

    private static void ReadFolder(
        Pending folder, Collector collector, List<Pending> children, string componentStore, FileTicker ticker)
    {
        (Node node, string path) = folder;
        using var listing = new FolderListing(path);

        // Ölçüm sürerken silinen klasör "okunamadı" sayılmaz. Kök ise orada olmak zorunda.
        node.IsUnreadable = !listing.IsOpen && (node.Parent is null || !listing.IsMissing);
        while (listing.MoveNext())
        {
            if ((listing.Attributes & FileAttributes.Directory) != 0)
            {
                if (!listing.IsLink)
                {
                    string name = listing.Name.ToString();
                    string childPath = Path.Join(path, name);
                    bool isStore = node.IsStore || childPath.Equals(componentStore, StringComparison.OrdinalIgnoreCase);
                    children.Add(new Pending(node.AddFolder(name, isStore), childPath));
                }

                continue;
            }

            long bytes = SizeOnDisk(path, listing);
            node.OwnFiles++;
            ticker.Tick(bytes);

            collector.Add(new FileUse(listing.FileId ?? 0, bytes, node, bytes >= MinimumBytes ? listing.Name.ToString() : null));
        }
    }

    private static long SizeOnDisk(string folder, FolderListing file)
    {
        if (DirectoryWalker.IsCloudOnly(file.Attributes))
        {
            return 0;
        }

        if (file.AllocationSize != 0 || file.Length == 0)
        {
            return file.AllocationSize;
        }

        // Windows'un kendi sıkıştırdığı (CompactOS) dosya listede sıfır görünür; gerçek yerini ayrıca söyler.
        uint low = Win32.GetCompressedFileSize(FileHandle.ToExtendedPath(Path.Join(folder, file.Name)), out uint high);
        return low == Win32.INVALID_FILE_SIZE && high == 0 ? 0 : ((long)high << 32) | low;
    }

    /// <summary>
    /// Dosyaları klasörlerine yazar. Birden çok adı olan dosya tek yerde sayılır ve o yer hep aynıdır; yoksa iki harita
    /// karşılaştırılınca hiç değişmemiş klasörler büyümüş ya da küçülmüş görünürdü.
    /// </summary>
    private static void CountFiles(IReadOnlyCollection<Collector> collectors, CancellationToken cancellation)
    {
        var files = new List<FileUse>();
        for (ulong shard = 0; shard < Shards; shard++)
        {
            cancellation.ThrowIfCancellationRequested();
            files.Clear();
            foreach (Collector collector in collectors)
            {
                collector.CopyTo(files, shard);
            }

            files.Sort(static (one, other) => one.Id.CompareTo(other.Id));

            int next;
            for (int first = 0; first < files.Count; first = next)
            {
                FileUse owner = files[first];
                long bytes = owner.Bytes;
                for (next = first + 1; next < files.Count && files[next].Id == owner.Id && owner.Id != 0; next++)
                {
                    // Windows dosyanın boyutunu yalnızca açıldığı adın yanında yeniler; öteki adlarında eskisi kalır.
                    bytes = Math.Max(bytes, files[next].Bytes);
                    if (IsBefore(files[next].Folder, owner.Folder))
                    {
                        owner = files[next];
                    }
                }

                owner.Folder.AddFile(owner with { Bytes = bytes });
            }
        }
    }

    private static bool IsBefore(Node one, Node other) => one.IsStore != other.IsStore
        ? other.IsStore
        : one != other && string.Compare(one.Location, other.Location, StringComparison.OrdinalIgnoreCase) < 0;

    /// <summary>Alt klasörleri üsttekilere ekler, büyükleri ayırır.</summary>
    private static SpaceFolder Fold(Node root, out int unreadable)
    {
        // Üst klasör altındakilerden önce gelir: sondan başa gidilince her klasörün altındakiler hazırdır.
        // Kendini çağıran bir işlev, çok derin klasörde yığını taşırırdı.
        var folders = new List<Node> { root };
        for (int i = 0; i < folders.Count; i++)
        {
            folders.AddRange(folders[i].Children);
        }

        unreadable = folders.Count(folder => folder.IsUnreadable);
        for (int i = folders.Count - 1; i > 0; i--)
        {
            folders[i].AddToParent();
        }

        return root.ToFolder();
    }

    private readonly record struct Pending(Node Node, string Path);

    /// <param name="Id">Dosyanın o diskteki kimliği. Dosya sistemi vermiyorsa sıfır; o zaman her ad ayrı dosya sayılır.</param>
    /// <param name="Name">Yalnızca büyük dosyada dolu.</param>
    private readonly record struct FileUse(long Id, long Bytes, Node Folder, string? Name);

    /// <summary>Bir iş parçacığının gördüğü dosyalar. Tek büyük liste, büyürken eskisiyle birlikte iki kat yer tutardı.</summary>
    private sealed class Collector
    {
        private const int ChunkSize = 2048;

        private readonly List<FileUse[]> _chunks = [];
        private int _used = ChunkSize;

        public void Add(FileUse file)
        {
            if (_used == ChunkSize)
            {
                _chunks.Add(new FileUse[ChunkSize]);
                _used = 0;
            }

            _chunks[^1][_used++] = file;
        }

        public void CopyTo(List<FileUse> files, ulong shard)
        {
            foreach (FileUse[] chunk in _chunks)
            {
                foreach (FileUse file in chunk.AsSpan(0, chunk == _chunks[^1] ? _used : ChunkSize))
                {
                    if ((ulong)file.Id % Shards == shard)
                    {
                        files.Add(file);
                    }
                }
            }
        }
    }

    /// <summary>Ölçülürken tutulan klasör. Aynı anda tek iş parçacığı yazar.</summary>
    private sealed class Node(string name, Node? parent, bool isStore)
    {
        private List<Node>? _children;
        private List<SpaceEntry>? _entries;
        private long _filesBelow;

        public string Name => name;

        public Node? Parent => parent;

        /// <summary>Windows'un bileşen deposunun içinde mi?</summary>
        public bool IsStore => isStore;

        public IReadOnlyList<Node> Children => _children ?? [];

        public long Bytes { get; set; }

        /// <summary>Doğrudan bu klasörde duran dosyaların sayısı.</summary>
        public int OwnFiles { get; set; }

        public bool IsUnreadable { get; set; }

        /// <summary>Kökten buraya kadar olan adlar.</summary>
        public string Location
        {
            get
            {
                var names = new Stack<string>();
                for (Node? folder = this; folder is not null; folder = folder.Parent)
                {
                    names.Push(folder.Name);
                }

                return string.Join('\\', names);
            }
        }

        public Node AddFolder(string child, bool childIsStore)
        {
            var folder = new Node(child, this, childIsStore);
            (_children ??= []).Add(folder);
            return folder;
        }

        public void AddFile(FileUse file)
        {
            Bytes += file.Bytes;
            if (file.Name is { } large)
            {
                (_entries ??= []).Add(new SpaceFile(large, file.Bytes));
            }
        }

        /// <summary>Altındakilerin hepsi eklendikten sonra çağrılır.</summary>
        public void AddToParent()
        {
            parent!.Bytes += Bytes;
            parent._filesBelow += OwnFiles + _filesBelow;
            if (Bytes >= MinimumBytes)
            {
                (parent._entries ??= []).Add(ToFolder());
            }
        }

        public SpaceFolder ToFolder()
        {
            SpaceEntry[] entries =
            [
                .. (_entries ?? [])
                    .OrderByDescending(entry => entry.Bytes)
                    .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
            ];
            return new SpaceFolder(name, Bytes, OwnFiles + _filesBelow, entries, OwnFiles + Children.Count - entries.Length);
        }
    }
}
