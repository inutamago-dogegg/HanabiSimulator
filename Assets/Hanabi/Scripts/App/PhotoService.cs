using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hanabi.UI;
using UnityEngine;

namespace Hanabi.App
{
    public sealed class PhotoService
    {
        readonly INightUi ui;
        public bool Busy { get; private set; }

        public PhotoService(INightUi ui) => this.ui = ui;

        public async UniTask TakeAsync(CancellationToken token, string path = null)
        {
            if (Busy)
                return;
            Busy = true;
            bool manual = path == null;
            try
            {
                ui.SetCapturing(true);
                byte[] png;
                try
                {
                    await UniTask.WaitForEndOfFrame(token);
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        png = image.EncodeToPNG();
                    }
                    finally
                    {
                        UnityEngine.Object.Destroy(image);
                    }
                }
                finally
                {
                    ui.SetCapturing(false);
                }

                path ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    "花火シミュレーター", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                await File.WriteAllBytesAsync(path, png, token).AsUniTask();
                if (manual)
                    ui.NotifyPhoto(path);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (manual)
                    ui.NotifyPhoto(null);
            }
            finally
            {
                Busy = false;
            }
        }
    }
}
