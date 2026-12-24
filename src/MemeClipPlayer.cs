// MemeClipPlayer.cs - plays a keyed clip over the HUD when the scorebug hits a corner.
//
// HOW THE GREEN GETS REMOVED
//
// Not here, and not at runtime at all. A built game cannot compile a shader, so there is no
// chroma-key pass to write; instead the clips arrive already keyed, as WebM files whose VP8
// stream carries a real alpha channel. Unity's VideoPlayer decodes that alpha natively on
// desktop, so the frame lands in the RenderTexture with transparent pixels where the green was
// and UI Toolkit alpha-blends it over the HUD like any other background image.
//
// tools/build-memeclips.ps1 is the one-off that produces those files: it keys a green-screen
// video with ffmpeg, cuts it into clips, and encodes VP8 with alpha into ScoreboardPaths
// .MemeClipsDir. Nothing ships in that folder, and an empty one is a fine state to be in - the
// bounce runs on its own and this class quietly reports that it has nothing to play.
//
// WHY THE VIDEOPLAYER IS BUILT ONCE AND KEPT
//
// Preparing a VideoPlayer costs long enough to be visible, and a corner hit wants a clip NOW.
// The player, its RenderTexture and its overlay element are therefore made on the first play and
// reused; only the url changes. The RenderTexture is resized when a clip's dimensions differ
// from the last one, which with a pack built by the script is almost never.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace CustomScoreboard.UI
{
    /// <summary>
    /// Owns the one VideoPlayer the mod uses, the texture it draws into and the element that
    /// shows it. Lives on the scorebug's GameObject; Dispose tears down all three.
    /// </summary>
    internal sealed class MemeClipPlayer
    {
        private readonly GameObject _owner;
        private readonly Action<string> _log;

        private VideoPlayer _video;
        private AudioSource _audio;
        private RenderTexture _texture;
        private VisualElement _overlay;

        /// <summary>
        /// The clip files, cached. Rebuilt by Refresh rather than per play: a corner hit should
        /// not go to the filesystem, and the folder does not change while the game runs unless
        /// the user has just built a pack, which is what the panel's RESCAN button is for.
        /// </summary>
        private readonly List<string> _clips = new List<string>();
        private bool _scanned;

        /// <summary>
        /// The clip played last, so a two-clip folder alternates instead of repeating. Not a full
        /// shuffle bag: with a pack of any size a plain random pick reads as random, and the only
        /// case that looks broken is the same clip twice in a row.
        /// </summary>
        private string _lastPlayed;

        /// <summary>When the current clip must come down regardless, as Time.unscaledTime.</summary>
        private float _hideAt;
        private bool _playing;

        public MemeClipPlayer(GameObject owner, Action<string> log)
        {
            _owner = owner;
            _log = log ?? (_ => { });
        }

        public bool IsPlaying => _playing;

        /// <summary>How many clips are available. The config panel reports this.</summary>
        public int ClipCount
        {
            get { EnsureScanned(); return _clips.Count; }
        }

        public static string ClipsFolder => ScoreboardPaths.MemeClipsDir;

        /// <summary>
        /// Re-reads the clips folder. Called from the panel after a pack is built, so the player
        /// picks up new files without a game restart.
        /// </summary>
        public void Refresh()
        {
            _scanned = false;
            EnsureScanned();
        }

        private void EnsureScanned()
        {
            if (_scanned) return;
            _scanned = true;
            _clips.Clear();

            try
            {
                string dir = ClipsFolder;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                // WebM only. An mp4 dropped in here would play, but with no alpha it would cover
                // the screen with an opaque rectangle, which is not the effect anyone wants -
                // better to ignore it than to let one file ruin the gag.
                foreach (string f in Directory.GetFiles(dir, "*.webm", SearchOption.TopDirectoryOnly))
                    _clips.Add(f);

                _log($"[CustomScoreboard] Meme clips: {_clips.Count} in {dir}");
            }
            catch (Exception ex)
            {
                _log($"[CustomScoreboard] Could not read the meme clips folder: {ex.Message}");
            }
        }

        /// <summary>
        /// Plays a clip picked at random, over <paramref name="root"/>. Does nothing when one is
        /// already running - a corner hit during a clip is not worth cutting the clip short for -
        /// or when the folder is empty.
        /// </summary>
        public void PlayRandom(VisualElement root, ScoreboardConfig c)
        {
            if (root == null || c == null || _playing) return;

            EnsureScanned();
            if (_clips.Count == 0)
            {
                _log("[CustomScoreboard] Corner hit, but there are no meme clips to play. "
                    + "Build a pack with tools/build-memeclips.ps1.");
                return;
            }

            string path = PickClip();
            if (string.IsNullOrEmpty(path)) return;

            try
            {
                EnsureBuilt(root);
                if (_video == null || _overlay == null) return;

                _overlay.BringToFront();

                _audio.volume = Mathf.Clamp01(c.memeClipVolume);
                _video.SetDirectAudioVolume(0, Mathf.Clamp01(c.memeClipVolume));

                _video.url = path;
                _lastPlayed = path;
                _pendingScale = Mathf.Clamp(c.memeClipScale, 0.1f, 1f);
                _hideAt = Time.unscaledTime + Mathf.Max(1f, c.memeClipMaxSeconds);
                _playing = true;

                _video.Prepare();
            }
            catch (Exception ex)
            {
                _log($"[CustomScoreboard] Meme clip failed to start: {ex.Message}");
                Hide();
            }
        }

        private float _pendingScale = 0.8f;

        private string PickClip()
        {
            if (_clips.Count == 1) return _clips[0];

            for (int attempt = 0; attempt < 8; attempt++)
            {
                string pick = _clips[UnityEngine.Random.Range(0, _clips.Count)];
                if (pick != _lastPlayed) return pick;
            }
            return _clips[UnityEngine.Random.Range(0, _clips.Count)];
        }

        /// <summary>
        /// Takes the clip down when it has finished or outstayed memeClipMaxSeconds. Driven from
        /// the scorebug's update rather than from loopPointReached alone, because a clip whose
        /// container lies about its duration would otherwise sit on the screen for good.
        /// </summary>
        public void Tick()
        {
            if (!_playing) return;
            if (Time.unscaledTime >= _hideAt) Hide();
        }

        private void EnsureBuilt(VisualElement root)
        {
            if (_overlay == null)
            {
                _overlay = new VisualElement();
                _overlay.name = "ScorebugMemeClip";
                _overlay.style.position = Position.Absolute;
                _overlay.style.left = 0;
                _overlay.style.top = 0;
                _overlay.style.right = 0;
                _overlay.style.bottom = 0;
                _overlay.style.alignItems = Align.Center;
                _overlay.style.justifyContent = Justify.Center;
                _overlay.style.display = DisplayStyle.None;
                // Never eat a click. The overlay covers the whole screen while a clip runs, and
                // the game's own buttons are underneath it.
                _overlay.pickingMode = PickingMode.Ignore;

                _frame = new VisualElement();
                _frame.name = "ScorebugMemeClipFrame";
                _frame.pickingMode = PickingMode.Ignore;
                _overlay.Add(_frame);

                root.Add(_overlay);
            }
            else if (_overlay.parent != root)
            {
                // The game rebuilt its panel under us - re-home rather than drawing into an
                // element that is no longer on screen.
                _overlay.RemoveFromHierarchy();
                root.Add(_overlay);
            }

            if (_video != null) return;

            _audio = _owner.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f; // a 2D overlay, not a sound coming from somewhere on the rink

            _video = _owner.AddComponent<VideoPlayer>();
            _video.playOnAwake = false;
            _video.isLooping = false;
            _video.source = VideoSource.Url;
            _video.renderMode = VideoRenderMode.RenderTexture;
            _video.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _video.EnableAudioTrack(0, true);
            _video.SetTargetAudioSource(0, _audio);
            // The clips are short and the game is already running: skipping frames to hold sync
            // is better than the whole game waiting on a decode.
            _video.skipOnDrop = true;
            _video.waitForFirstFrame = true;

            _video.prepareCompleted += OnPrepared;
            _video.loopPointReached += OnFinished;
            _video.errorReceived += OnError;
        }

        private VisualElement _frame;

        private void OnPrepared(VideoPlayer vp)
        {
            try
            {
                int w = (int)vp.width;
                int h = (int)vp.height;
                if (w <= 0 || h <= 0) { Hide(); return; }

                if (_texture == null || _texture.width != w || _texture.height != h)
                {
                    if (_texture != null) { _texture.Release(); UnityEngine.Object.Destroy(_texture); }
                    // ARGB32 and not the default: the whole point is the alpha channel, and a
                    // format without one would key the green out to black instead of to nothing.
                    _texture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                    _texture.Create();
                }

                // Clear to fully transparent before the first frame lands. A fresh RenderTexture
                // is undefined, and on a clip that is mostly transparent the leftovers would show
                // through everywhere the video does not paint.
                var prev = RenderTexture.active;
                RenderTexture.active = _texture;
                GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
                RenderTexture.active = prev;

                vp.targetTexture = _texture;

                SizeFrame(w, h);
                _frame.style.backgroundImage = Background.FromRenderTexture(_texture);

                _overlay.style.display = DisplayStyle.Flex;
                _overlay.BringToFront();

                // The real length, now it is known, unless the cap is shorter.
                if (vp.frameCount > 0 && vp.frameRate > 0f)
                {
                    float seconds = (float)(vp.frameCount / vp.frameRate);
                    _hideAt = Mathf.Min(_hideAt, Time.unscaledTime + seconds + 0.25f);
                }

                vp.Play();
            }
            catch (Exception ex)
            {
                _log($"[CustomScoreboard] Meme clip failed to prepare: {ex.Message}");
                Hide();
            }
        }

        /// <summary>
        /// Sizes the clip to memeClipScale of the screen's HEIGHT, keeping its aspect ratio, and
        /// pulls it in if that would make it wider than the screen. Height rather than width
        /// because the overlay is as tall as the screen and a 16:9 clip at full width on an
        /// ultrawide would stand taller than the display.
        /// </summary>
        private void SizeFrame(int w, int h)
        {
            float screenH = _overlay.resolvedStyle.height;
            float screenW = _overlay.resolvedStyle.width;
            if (float.IsNaN(screenH) || screenH <= 0f) screenH = 1080f;
            if (float.IsNaN(screenW) || screenW <= 0f) screenW = 1920f;

            float targetH = screenH * _pendingScale;
            float targetW = targetH * ((float)w / h);

            if (targetW > screenW * _pendingScale)
            {
                targetW = screenW * _pendingScale;
                targetH = targetW * ((float)h / w);
            }

            _frame.style.width = targetW;
            _frame.style.height = targetH;
        }

        private void OnFinished(VideoPlayer vp)
        {
            Hide();
        }

        private void OnError(VideoPlayer vp, string message)
        {
            _log($"[CustomScoreboard] Meme clip error: {message}");
            Hide();
        }

        /// <summary>Takes the clip down. Idempotent, and safe with nothing built yet.</summary>
        public void Hide()
        {
            _playing = false;
            try
            {
                if (_video != null && _video.isPlaying) _video.Stop();
                if (_audio != null) _audio.Stop();
                if (_overlay != null) _overlay.style.display = DisplayStyle.None;
            }
            catch { }
        }

        /// <summary>
        /// Everything this owns, released. The components go with the GameObject when the
        /// scorebug is destroyed, but the RenderTexture and the element do not, and the panel can
        /// rebuild the scorebug any number of times in a session.
        /// </summary>
        public void Dispose()
        {
            Hide();
            try
            {
                if (_video != null)
                {
                    _video.prepareCompleted -= OnPrepared;
                    _video.loopPointReached -= OnFinished;
                    _video.errorReceived -= OnError;
                    UnityEngine.Object.Destroy(_video);
                    _video = null;
                }
                if (_audio != null) { UnityEngine.Object.Destroy(_audio); _audio = null; }
                if (_texture != null) { _texture.Release(); UnityEngine.Object.Destroy(_texture); _texture = null; }
                if (_overlay != null) { _overlay.RemoveFromHierarchy(); _overlay = null; _frame = null; }
            }
            catch { }
        }
    }
}
