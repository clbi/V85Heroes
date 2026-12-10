using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using V85Heroes.Core.Models;

namespace V85Heroes.App;

/// <summary>
/// Öppnar ett nytt mail med statistikfilen bifogad. Använder Windows Simple MAPI, som
/// fungerar med Outlook (klassisk), Thunderbird m.fl. Finns inget sådant mailprogram
/// öppnas ett vanligt mailto-mail och mappen med filen, så att den kan dras in i mailet.
/// </summary>
public static class MailSender
{
    public static string Share(string attachmentPath, string groupName, IEnumerable<Participant> participants)
    {
        var recipients = participants
            .Where(p => p.Active && p.Email.Contains('@'))
            .Select(p => (p.Name, p.Email.Trim()))
            .ToList();
        var subject = $"{groupName} – statistik {DateTime.Now:d MMMM yyyy}";
        var body = $"Hej!\n\nHär kommer senaste statistiken för {groupName}. Öppna bifogad fil i webbläsaren för grafer och topplistor.\n\nLycka till på lördag!";

        if (App.SmokeTest) return "Mail hoppas över i röktest.";

        try
        {
            var code = SendMapi(recipients, subject, body, attachmentPath);
            if (code is SUCCESS_SUCCESS) return "Mailet är skapat med statistiken bifogad.";
            if (code is MAPI_USER_ABORT) return "Mailet avbröts.";
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or COMException or SEHException)
        {
            App.Log(ex);
        }

        // Reserv: mailto + visa filen i Utforskaren.
        var to = string.Join(";", recipients.Select(r => r.Item2));
        var mailto = $"mailto:{Uri.EscapeDataString(to).Replace("%3B", ";").Replace("%40", "@")}" +
                     $"?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body + "\n\n(Bifoga filen " + Path.GetFileName(attachmentPath) + ")")}";
        try { Process.Start(new ProcessStartInfo(mailto) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception ex) { App.Log(ex); }
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{attachmentPath}\"") { UseShellExecute = true });
        return "Mailprogrammet kunde inte bifoga filen automatiskt. Dra in filen från mappen som öppnades.";
    }

    // ---- Simple MAPI (MAPISendMailW) ----
    private const int SUCCESS_SUCCESS = 0;
    private const int MAPI_USER_ABORT = 1;
    private const int MAPI_LOGON_UI = 0x1;
    private const int MAPI_DIALOG = 0x8;
    private const int MAPI_TO = 1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MapiMessageW
    {
        public int Reserved;
        public string? Subject;
        public string? NoteText;
        public string? MessageType;
        public string? DateReceived;
        public string? ConversationID;
        public int Flags;
        public IntPtr Originator;
        public int RecipCount;
        public IntPtr Recips;
        public int FileCount;
        public IntPtr Files;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MapiRecipDescW
    {
        public int Reserved;
        public int RecipClass;
        public string? Name;
        public string? Address;
        public int EIDSize;
        public IntPtr EntryID;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MapiFileDescW
    {
        public int Reserved;
        public int Flags;
        public int Position;
        public string? PathName;
        public string? FileName;
        public IntPtr FileType;
    }

    [DllImport("mapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "MAPISendMailW")]
    private static extern int MAPISendMailW(IntPtr session, IntPtr uiParam, ref MapiMessageW message, int flags, int reserved);

    private static int SendMapi(List<(string Name, string Email)> recipients, string subject, string body, string path)
    {
        var allocated = new List<IntPtr>();
        try
        {
            var recipSize = Marshal.SizeOf<MapiRecipDescW>();
            var recips = IntPtr.Zero;
            if (recipients.Count > 0)
            {
                recips = Marshal.AllocHGlobal(recipSize * recipients.Count);
                allocated.Add(recips);
                for (var i = 0; i < recipients.Count; i++)
                {
                    var r = new MapiRecipDescW { RecipClass = MAPI_TO, Name = recipients[i].Name, Address = "SMTP:" + recipients[i].Email };
                    Marshal.StructureToPtr(r, recips + i * recipSize, false);
                }
            }

            var file = new MapiFileDescW { Position = -1, PathName = path, FileName = Path.GetFileName(path) };
            var files = Marshal.AllocHGlobal(Marshal.SizeOf<MapiFileDescW>());
            allocated.Add(files);
            Marshal.StructureToPtr(file, files, false);

            var msg = new MapiMessageW
            {
                Subject = subject,
                NoteText = body,
                RecipCount = recipients.Count,
                Recips = recips,
                FileCount = 1,
                Files = files,
            };
            return MAPISendMailW(IntPtr.Zero, IntPtr.Zero, ref msg, MAPI_DIALOG | MAPI_LOGON_UI, 0);
        }
        finally
        {
            // Strängar i strukturerna frigörs med DestroyStructure.
            if (recipients.Count > 0)
                for (var i = 0; i < recipients.Count; i++)
                    Marshal.DestroyStructure<MapiRecipDescW>(allocated[0] + i * Marshal.SizeOf<MapiRecipDescW>());
            Marshal.DestroyStructure<MapiFileDescW>(allocated[^1]);
            foreach (var p in allocated) Marshal.FreeHGlobal(p);
        }
    }
}
