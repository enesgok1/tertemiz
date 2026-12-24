using System.Diagnostics;
using System.Text;
using Microsoft.Win32.SafeHandles;
using Tertemiz.SmokeTest;

// Derlenmiş Tertemiz.exe'yi görünmeyen bir masaüstünde açıp dener: ekrana pencere gelmez, o sırada bilgisayarı kullanan
// kişi rahatsız olmaz. Gerçek bilgisayarı tarar, bütün sayfaları gezer, hatırlatmayı dener; hiçbir silme düğmesine basmaz.
//
//   dotnet run --project tests/Tertemiz.SmokeTest -- [--normal-kullanici] [Tertemiz.exe]
//
//   --normal-kullanici   Yönetici yetkisi olmadan dener. UAC kapalı bilgisayarda her program yönetici olarak açılır,
//                        sıradan bir kullanıcının göreceği hal ancak böyle denenebilir.
//   Tertemiz.exe         Verilmezse bulunulan klasördeki.
//
// Dönen değer olumsuz denetim sayısıdır; 0 ise her şey yolunda.
const string NormalUserOption = "--normal-kullanici";

// Görünmeyen masaüstünü kurunca kendini orada bu seçenekle yeniden başlatır.
const string InsideOption = "--gizli-masaustunde";

Console.OutputEncoding = Encoding.UTF8;
if (args is [InsideOption, string program, string log])
{
    using var writer = new StreamWriter(log);
    return new Tour(program, writer).Run();
}

bool asNormalUser = args is [NormalUserOption, ..];
string[] rest = asNormalUser ? args[1..] : args;
if (rest is [_, _, ..] or [['-', ..]])
{
    Console.WriteLine($"Kullanım: Tertemiz.SmokeTest [{NormalUserOption}] [Tertemiz.exe yolu]");
    return 1;
}

string target = Path.GetFullPath(rest.FirstOrDefault() ?? "Tertemiz.exe");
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
    using SafeAccessTokenHandle? user = asNormalUser ? NormalUser.CreateToken() : null;
    int result = HiddenDesktop.Run(Environment.ProcessPath!, [InsideOption, target, record], TimeSpan.FromMinutes(3), user);
    Console.WriteLine(File.ReadAllText(record));
    return result;
}
finally
{
    File.Delete(record);
}
