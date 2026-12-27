using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace GameZombie.Client
{
    /// <summary>
    /// Films a match picture by picture (-gz-film): game time moves on by 1/60 s per picture however long that picture takes to
    /// draw, so the film is smooth and in step with its sound on any machine. tools/film.cmd joins film.mjpeg and film.wav.
    /// </summary>
    internal sealed class FilmRecorder : MonoBehaviour
    {
        private const int PicturesPerSecond = 60, JpegQuality = 92, MostPending = 8;

        private readonly Queue<Task<byte[]>> _pictures = new Queue<Task<byte[]>>();
        private FileStream _film;
        private MixRecorder _sound;
        private RenderTexture _screen;
        private float[] _samples = Array.Empty<float>();
        private int _channels, _requested, _received;

        /// <summary>How long the film is so far.</summary>
        internal float Seconds => _requested / (float)PicturesPerSecond;

        public void Begin(string folder)
        {
            Directory.CreateDirectory(folder);
            _film = new FileStream(Path.Combine(folder, "film.mjpeg"), FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20);
            _sound = new MixRecorder(Path.Combine(folder, "film.wav"), AudioSettings.outputSampleRate);
            _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            _screen = new RenderTexture(Screen.width, Screen.height, 0, GraphicsFormat.R8G8B8A8_SRGB);
            Time.captureFramerate = PicturesPerSecond;
            if (!AudioRenderer.Start()) Debug.LogWarning("The film has no sound: the audio system cannot be rendered.");
            StartCoroutine(Film());
        }

        private IEnumerator Film()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(_screen);
                _requested++;
                AsyncGPUReadback.Request(_screen, 0, GraphicsFormat.R8G8B8A8_SRGB, Receive);
                Listen();
                if (_requested - _received > 3) AsyncGPUReadback.WaitAllRequests();
                Write(MostPending);
            }
        }

        private void Receive(AsyncGPUReadbackRequest request)
        {
            _received++;
            if (request.hasError)
            {
                Debug.LogError("The film misses picture " + _received);
                return;
            }
            byte[] pixels = request.GetData<byte>().ToArray();
            uint width = (uint)request.width, height = (uint)request.height;
            _pictures.Enqueue(Task.Run(() => ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, width, height, 0, JpegQuality)));
        }

        /// <summary>The sound of exactly the time this picture stands for.</summary>
        private void Listen()
        {
            // Whole blocks only, so many a picture gets none. The call is due all the same: it carries the rest over.
            int count = AudioRenderer.GetSampleCountForCaptureFrame() * _channels;
            using (var mix = new NativeArray<float>(count, Allocator.Temp))
            {
                if (!AudioRenderer.Render(mix) || count == 0) return;
                if (_samples.Length != count) _samples = new float[count];
                mix.CopyTo(_samples);
            }
            _sound.Push(_samples, _channels);
            _sound.Save();
        }

        private void Write(int leave)
        {
            while (_pictures.Count > 0 && (_pictures.Count > leave || _pictures.Peek().IsCompleted))
            {
                byte[] picture = _pictures.Dequeue().Result;
                _film.Write(picture, 0, picture.Length);
            }
        }

        private void OnDestroy()
        {
            if (_film == null) return;
            AsyncGPUReadback.WaitAllRequests();
            Write(0);
            _film.Dispose();
            _sound.Dispose();
            AudioRenderer.Stop();
            Time.captureFramerate = 0;
            _screen.Release();
            Debug.Log("Film: " + _received + " pictures, " + Screen.width + " x " + Screen.height);
        }
    }
}
