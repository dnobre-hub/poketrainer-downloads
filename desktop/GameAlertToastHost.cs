using System.Media;
using System.Drawing.Drawing2D;

namespace G_Pokefarm;

// Avisos WinForms leves: nenhum WebView adicional e nenhuma ativacao da janela.
internal sealed class GameAlertToastHost : IDisposable
{
    private readonly List<ToastWindow> visible = new();
    private readonly MemoryStream soundData = new(CreateSoftSound());
    private readonly SoundPlayer sound;
    private DateTime lastSoundUtc = DateTime.MinValue;
    private Rectangle workingArea;
    private bool disposed;
    private readonly Queue<PendingToast> pending = new();
    private readonly Func<Form,Rectangle> areaProvider;
    private readonly bool playSound;
    private bool draining;
    private readonly HashSet<string> deliveredIds=new();
    private readonly Queue<string> deliveredOrder=new();
    private sealed record PendingToast(Form Owner,int AccountId,string Message,Action Clicked,string? Nick,string? Id,string? EventType,string? Icon);
    internal static string? SafeItemIcon(string? value)=>value!=null&&value.Length<200&&System.Text.RegularExpressions.Regex.IsMatch(value,@"^/(assets|img|site|items)/[\w/.-]+$")&&!value.Contains("..")?value:null;
    private static readonly HttpClient iconHttp=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(5)};
    private static readonly Dictionary<string,Task<byte[]?>> iconCache=new();
    private static async Task<Image?> LoadItemIconAsync(string path)
    {
        Task<byte[]?> task;
        lock(iconCache){if(!iconCache.TryGetValue(path,out task!)){if(iconCache.Count>=128)iconCache.Remove(iconCache.Keys.First());task=DownloadIconAsync(path);iconCache[path]=task;}}
        var bytes=await task;if(bytes==null)return null;
        try{using var stream=new MemoryStream(bytes);using var image=Image.FromStream(stream);if(image.Width>1024||image.Height>1024)return null;return new Bitmap(image);}catch(Exception ex)when(ex is ArgumentException or OutOfMemoryException){return null;}
    }
    private static async Task<byte[]?> DownloadIconAsync(string path)
    {
        if(SafeItemIcon(path)==null)return null;
        try{using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(5));using var response=await iconHttp.GetAsync("https://pokeidle.io"+path,HttpCompletionOption.ResponseHeadersRead,timeout.Token);if(!response.IsSuccessStatusCode||response.Content.Headers.ContentLength>131072)return null;
            using var input=await response.Content.ReadAsStreamAsync(timeout.Token);using var output=new MemoryStream();var buffer=new byte[8192];int read;while((read=await input.ReadAsync(buffer,timeout.Token))>0){if(output.Length+read>131072)return null;output.Write(buffer,0,read);}return output.ToArray();}
        catch(Exception ex)when(ex is HttpRequestException or IOException or OperationCanceledException){return null;}
    }
    internal static bool IsShinyType(string? eventType)=>eventType is "shiny-seen" or "shiny-captured";
    internal int VisibleCount=>visible.Count;
    internal int PendingCount=>pending.Count;

    public GameAlertToastHost(Func<Form,Rectangle>? workingAreaProvider=null,bool playSound=true)
    {
        sound = new SoundPlayer(soundData);this.playSound=playSound;
        areaProvider=workingAreaProvider??(owner=>Screen.FromRectangle(owner.WindowState==FormWindowState.Minimized?owner.RestoreBounds:owner.Bounds).WorkingArea);
    }

    public void Show(Form owner, int accountId, string message, Action clicked, string? accountNick = null,string? alertId=null,string? eventType=null,string? itemIcon=null)
    {
        if (disposed || owner.IsDisposed) return;
        if(alertId!=null&&!deliveredIds.Add(alertId))return;
        if(alertId!=null){deliveredOrder.Enqueue(alertId);while(deliveredOrder.Count>4000)deliveredIds.Remove(deliveredOrder.Dequeue());}
        if(alertId!=null&&(visible.Any(t=>(string?)t.Tag==alertId)||pending.Any(t=>t.Id==alertId)))return;
        // Três janelas, com fila de eventos separados. O histórico guarda os últimos 1.000.
        if(pending.Count>=1000)pending.Dequeue();
        pending.Enqueue(new PendingToast(owner,accountId,message,clicked,accountNick,alertId,eventType,SafeItemIcon(itemIcon)));
        Drain();
    }

    private void Drain()
    {
        if(disposed||draining)return;
        draining=true;
        try
        {
            while(visible.Count<3&&pending.TryDequeue(out var entry))
            {
                if(entry.Owner.IsDisposed)continue;
                workingArea=areaProvider(entry.Owner);
                var toast=new ToastWindow(entry.AccountId,entry.Message,entry.Clicked,entry.Nick,entry.EventType,entry.Icon){Tag=entry.Id};
                visible.Add(toast);
                toast.FormClosed+=(_,_)=>{visible.Remove(toast);Reposition();Drain();};
                Reposition();toast.Show();Reposition();
                if(playSound&&DateTime.UtcNow-lastSoundUtc>=TimeSpan.FromSeconds(2))
                {
                    lastSoundUtc=DateTime.UtcNow;
                    try{sound.Play();}
                    catch(Exception ex)when(ex is InvalidOperationException or IOException or TimeoutException){}
                }
            }
        }
        finally{draining=false;}
    }

    public void Dismiss(string alertId)
    {
        if(disposed)return;
        var kept=pending.Where(t=>t.Id!=alertId).ToArray();pending.Clear();foreach(var entry in kept)pending.Enqueue(entry);
        foreach(var toast in visible.Where(t=>(string?)t.Tag==alertId).ToArray())toast.Close();
    }

    public void Clear()
    {
        pending.Clear();foreach(var toast in visible.ToArray())toast.Close();
        sound.Stop();
    }

    private void Reposition()
    {
        int bottom = workingArea.Bottom - 12;
        foreach (var toast in visible.AsEnumerable().Reverse())
        {
            toast.Location = new Point(workingArea.Right - toast.Width - 12, bottom - toast.Height);
            bottom -= toast.Height + 8;
        }
    }

    internal static byte[] CreateSoftSound()
    {
        const int sampleRate = 22050, samples = 4410; // 200 ms, mono, amplitude baixa.
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16);
        writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate);
        writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
        for (int i = 0; i < samples; i++)
        {
            double envelope = Math.Sin(Math.PI * i / (samples - 1));
            writer.Write((short)(short.MaxValue * 0.045 * envelope * Math.Sin(2 * Math.PI * 660 * i / sampleRate)));
        }
        return buffer.ToArray();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        pending.Clear();
        foreach (var toast in visible.ToArray()) toast.Close();
        sound.Stop(); sound.Dispose(); soundData.Dispose();
    }

    private sealed class ToastWindow : Form
    {
        private readonly System.Windows.Forms.Timer expiry = new() { Interval = 7000 };
        private readonly Font headerFont = TrainerTypography.Create(10, FontStyle.Bold);
        private readonly Font messageFont = TrainerTypography.Create(11);
        private readonly Font accountFont = TrainerTypography.Create(9,FontStyle.Bold);
        private readonly bool shiny;
        private PictureBox? itemPicture;
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000080; return cp; }
        }

        public ToastWindow(int accountId, string message, Action clicked, string? accountNick = null,string? eventType=null,string? itemIcon=null)
        {
            shiny=IsShinyType(eventType);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(426, 156);
            DoubleBuffered = true;
            ResizeRedraw = true;
            Opacity = 0.92;
            BackColor = Color.FromArgb(35, 32, 31);
            ForeColor = Color.FromArgb(244, 230, 220);
            var heading = new Label { Text = "POKETRAINER · ALERTA",
                Font = headerFont, Location = new Point(53, 12), Size = new Size(325, 24),
                BackColor=Color.Transparent,ForeColor=shiny?Color.FromArgb(255,223,142):Color.FromArgb(226, 173, 133) };
            var account = new Label { Text=$"Conta {accountId}"+(string.IsNullOrWhiteSpace(accountNick)?"":" · "+accountNick),
                Font=accountFont,Location=new Point(74,55),Size=new Size(330,22),AutoEllipsis=true,
                BackColor=Color.Transparent,ForeColor=shiny?Color.FromArgb(241,209,145):Color.FromArgb(226, 173, 133) };
            var body = new Label { Text = message, Font = messageFont,
                Location = new Point(74,82), Size = new Size(329,57), AutoEllipsis = true,BackColor=Color.Transparent };
            var close = new Label { Text = "×", Font = messageFont, TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(389, 8), Size = new Size(28, 28), Cursor = Cursors.Hand,BackColor=Color.Transparent,
                AccessibleName = "Fechar notificacao" };
            Controls.AddRange(new Control[] { heading, account, body, close });
            if(SafeItemIcon(itemIcon) is string iconPath){itemPicture=new PictureBox{Location=new Point(16,67),Size=new Size(46,46),SizeMode=PictureBoxSizeMode.Zoom,BackColor=Color.Transparent};Controls.Add(itemPicture);itemPicture.Click+=(_,_)=>{clicked();Close();};Shown+=async(_,_)=>{var image=await LoadItemIconAsync(iconPath);if(IsDisposed||Disposing){image?.Dispose();return;}itemPicture.Image=image;Invalidate();};}

            Cursor = Cursors.Hand;
            void Dismiss(object? sender, EventArgs e) { clicked(); Close(); }
            Click += Dismiss; heading.Click += Dismiss; account.Click += Dismiss; body.Click += Dismiss; close.Click += Dismiss;
            expiry.Tick += (_, _) => Close();
            Shown += (_, _) => expiry.Start();
            AccessibleName = $"Conta {accountId}: {message}";
            UpdateCorners();
        }

        private GraphicsPath Outline()
        {
            float radius=18*DeviceDpi/96f,d=radius*2;
            var path=new GraphicsPath();
            var r=new RectangleF(.5f,.5f,Math.Max(1,ClientSize.Width-1),Math.Max(1,ClientSize.Height-1));
            path.AddArc(r.Left,r.Top,d,d,180,90);path.AddArc(r.Right-d,r.Top,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.Left,r.Bottom-d,d,d,90,90);path.CloseFigure();
            return path;
        }
        private void UpdateCorners()
        {
            if(ClientSize.Width<40||ClientSize.Height<40)return;
            using var path=Outline();var previous=Region;Region=new Region(path);previous?.Dispose();
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);UpdateCorners();}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using var path=Outline();
            using var surface=new LinearGradientBrush(ClientRectangle,shiny?Color.FromArgb(53,45,28):Color.FromArgb(66, 46, 31),Color.FromArgb(40, 35, 31),70f);
            e.Graphics.FillPath(surface,path);
            float scale=DeviceDpi/96f;
            using var top=new SolidBrush(shiny?Color.FromArgb(65,49,23):Color.FromArgb(75, 52, 35));
            var old=e.Graphics.Save();e.Graphics.SetClip(path);e.Graphics.FillRectangle(top,0,0,Width,43*scale);e.Graphics.Restore(old);
            if(shiny){var clipped=e.Graphics.Save();e.Graphics.SetClip(path);for(int width=16;width>=4;width-=4){using var glow=new Pen(Color.FromArgb(17,255,209,88),width*scale);e.Graphics.DrawPath(glow,path);}e.Graphics.Restore(clipped);}
            using var border=new Pen(shiny?Color.FromArgb(245,199,89):Color.FromArgb(215, 142, 87),1.4f*scale);e.Graphics.DrawPath(border,path);
            using var orange=new SolidBrush(shiny?Color.FromArgb(255,219,112):Color.FromArgb(218, 151, 99));
            using var amber=new SolidBrush(shiny?Color.FromArgb(221,173,69):Color.FromArgb(218, 148, 95));
            e.Graphics.FillEllipse(orange,16*scale,19*scale,7*scale,7*scale);
            e.Graphics.FillEllipse(amber,29*scale,19*scale,7*scale,7*scale);
            if(itemPicture?.Image==null)e.Graphics.FillEllipse(orange,20*scale,73*scale,38*scale,38*scale);
            using var mark=TrainerTypography.Create(18,FontStyle.Bold);
            using var dark=new SolidBrush(Color.FromArgb(45, 31, 21));
            using var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
            if(itemPicture?.Image==null)e.Graphics.DrawString(shiny?"✦":"!",mark,dark,new RectangleF(20*scale,72*scale,38*scale,38*scale),format);
            if(shiny){using var glint=new SolidBrush(Color.FromArgb(255,236,170));foreach(var point in new[]{new PointF(365*scale,53*scale),new PointF(53*scale,127*scale)}){float r=4*scale;e.Graphics.FillPolygon(glint,new[]{new PointF(point.X,point.Y-r),new PointF(point.X+r/3,point.Y-r/3),new PointF(point.X+r,point.Y),new PointF(point.X+r/3,point.Y+r/3),new PointF(point.X,point.Y+r),new PointF(point.X-r/3,point.Y+r/3),new PointF(point.X-r,point.Y),new PointF(point.X-r/3,point.Y-r/3)});}}
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {expiry.Dispose();itemPicture?.Image?.Dispose();}
            base.Dispose(disposing);
            if (disposing) { headerFont.Dispose(); messageFont.Dispose(); accountFont.Dispose(); }
        }
    }
}
