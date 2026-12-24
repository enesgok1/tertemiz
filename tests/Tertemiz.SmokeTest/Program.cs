using System.Diagnostics;
using System.Text;
using Tertemiz.SmokeTest;

// Derlenmiş Tertemiz.exe'yi görünmeyen bir masaüstünde açıp dener: ekrana pencere gelmez, o sırada bilgisayarı kullanan
// kişi rahatsız olmaz. Gerçek bilgisayarı tarar, bütün sayfaları gezer, hatırlatmayı dener; hiçbir silme düğmesine basmaz.
//
//   dotnet run --project tests/Tertemiz.SmokeTest [-- <Tertemiz.exe>]   yol verilmezse bulunulan klasördeki Tertemiz.exe
//
// Görünmeyen masaüstünü kurunca kendini orada iki değerle (program, günlük dosyası) yeniden başlatır.
//
// Dönen değer olumsuz denetim sayısıdır; 0 ise her şey yolunda.
Console.OutputEncoding = Encoding.UTF8;
switch (args)
{
    case [string program, string log]:
        using (var writer = new StreamWriter(log))
        {
            return new Tour(program, writer).Run();
        }

    case [] or [_]:
        string target = Path.GetFullPath(args.FirstOrDefault() ?? "Tertemiz.exe");
        if (!File.Exists(target))
        {
            Console.WriteLine($"Bulunamadı: {target}. Önce derle.cmd ile üret.");
            return 1;
        }

        if (new[] { "Tertemiz", Path.GetFileNameWithoutExtension(target) }.Any(name => Process.GetProcessesByName(name).Length > 0))
        {
            Console.WriteLine("Tertemiz şu an açık. Deneme ona karışmasın diye kapatıp yeniden dene.");
            return 1;
        }

        string record = Path.GetTempFileName();
        try
        {
            int result = HiddenDesktop.Run(Environment.ProcessPath!, [target, record], TimeSpan.FromMinutes(3));
            Console.WriteLine(File.ReadAllText(record));
            return result;
        }
        finally
        {
            File.Delete(record);
        }

    default:
        Console.WriteLine("Kullanım: Tertemiz.SmokeTest [Tertemiz.exe yolu]");
        return 1;
}
