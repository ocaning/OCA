// OCA: çalan müzik (Windows medya denetimi)
// Not: .NET Framework 4.8 derleyicisi WinRT işlemlerini 'await' ile bekleyemediği için
// işlemler "Completed" geri çağrısıyla izlenir ve sonuç arayüz iş parçacığına aktarılır.
using System;
using Windows.Foundation;
using Windows.Media.Control;

namespace OCA
{
    public static class Media
    {
        static GlobalSystemMediaTransportControlsSessionManager mgr;
        static bool busy;
        public static bool Has;
        public static string Title = "", Artist = "";
        public static bool Playing;
        public static event Action Changed;

        // Tanıtım görüntüsü için örnek çalan parça
        public static void Demo(string title, string artist) { Has = true; Title = title; Artist = artist; Playing = true; if (Changed != null) Changed(); }

        static void Then<T>(IAsyncOperation<T> op, Action<T> done, Action fail)
        {
            op.Completed = (o, status) =>
            {
                if (status == AsyncStatus.Completed)
                {
                    T r;
                    try { r = o.GetResults(); }
                    catch { if (fail != null) App.OnUi(fail); return; }
                    App.OnUi(() => done(r));
                }
                else if (fail != null) App.OnUi(fail);
            };
        }

        public static void Init()
        {
            try
            {
                Then(GlobalSystemMediaTransportControlsSessionManager.RequestAsync(), m => { mgr = m; Refresh(); }, null);
            }
            catch (Exception e) { App.Log("Medya baslatilamadi: " + e.Message); }
        }

        static GlobalSystemMediaTransportControlsSession Session()
        {
            try { return mgr != null ? mgr.GetCurrentSession() : null; } catch { return null; }
        }

        public static void Refresh()
        {
            if (mgr == null || busy) return;
            var s = Session();
            if (s == null) { Set(false, "", "", false); return; }
            busy = true;
            try
            {
                Then(s.TryGetMediaPropertiesAsync(), p =>
                {
                    busy = false;
                    bool playing = false;
                    try
                    {
                        var pb = s.GetPlaybackInfo();
                        playing = pb != null && pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    }
                    catch { }
                    string t = p != null && p.Title != null ? p.Title : "";
                    string a = p != null && p.Artist != null ? p.Artist : "";
                    Set(t.Length > 0, t, a, playing);
                }, () => { busy = false; });
            }
            catch { busy = false; }
        }

        static void Set(bool has, string t, string a, bool playing)
        {
            bool ch = has != Has || t != Title || a != Artist || playing != Playing;
            Has = has; Title = t; Artist = a; Playing = playing;
            if (ch && Changed != null) Changed();
        }

        public static void PlayPause() { Do(s => s.TryTogglePlayPauseAsync()); }
        public static void Next() { Do(s => s.TrySkipNextAsync()); }
        public static void Prev() { Do(s => s.TrySkipPreviousAsync()); }

        static void Do(Func<GlobalSystemMediaTransportControlsSession, IAsyncOperation<bool>> act)
        {
            var s = Session();
            if (s == null) return;
            try { Then(act(s), ok => Refresh(), null); } catch { }
        }
    }
}
