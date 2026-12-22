using System;
using Ked.Samples.UI;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.ProjectUI
{
    public sealed class ProjectDialogueView : IDisposable
    {
        private readonly Func<PlayDialogueBox> _box;
        private readonly Func<bool> _visible;
        private readonly bool _schedule;
        public int DateTop => _accepted?.DateTop ?? 40;
        public int InitialRapport => _accepted?.InitialRapport ?? 0;

        public ProjectDialogueView(Func<PlayDialogueBox> box, Func<bool> visible, bool schedule = false)
        {
            _box = box;
            _visible = visible;
            _schedule = schedule;
        }
        private string _designRoot;
        private DialogueDesign _requested, _accepted;
        private Task<DialogueDesign> _readingDesign;
        private Sprite _dialogueSprite;
        private PlayDialogueBox _boundBox;
        private object _renderedLine;
        private bool _focused, _pendingAck;
        private double _nextRead, _nextFullRead;

        public void WatchDialogue(string project, bool live)
        {
            _readingDesign = null;
            CommitDesign(DialogueDesign.Read(project, schedule: _schedule));
            _designRoot = live ? project : null;
        }

        public void PollDialogue()
        {
            if (_accepted != null && _boundBox != _box())
            {
                _boundBox = _box();
                _boundBox.ApplyProjectDialogue(_dialogueSprite, _accepted.Bottom, _accepted.Size);
                _renderedLine = null;
            }
            if (_designRoot == null) return;
            if (_readingDesign != null)
            {
                if (!_readingDesign.IsCompleted) return;
                var task = _readingDesign;
                _readingDesign = null;
                if (task.IsFaulted)
                {
                    Debug.LogWarning("[Dialogue] " + task.Exception.GetBaseException().GetType().Name);
                    _nextRead = Time.realtimeSinceStartupAsDouble + 1;
                    return;
                }
                CommitDesign(task.GetAwaiter().GetResult());
            }
            double now = Time.realtimeSinceStartupAsDouble;
            bool returned = !_focused && Application.isFocused;
            _focused = Application.isFocused;
            if (!returned && now < _nextRead) return;
            _nextRead = now + 0.2;
            bool verify = returned || now >= _nextFullRead;
            if (verify) _nextFullRead = now + 5;
            string folder = _designRoot;
            var prior = verify ? null : _requested;
            _readingDesign = Task.Run(() => DialogueDesign.Read(folder, prior, _schedule));
        }

        private void CommitDesign(DialogueDesign next)
        {
            if (_requested != null && next.Digest == _requested.Digest && next.Reason == _requested.Reason &&
                next.Property == _requested.Property) return;
            _requested = next;
            _renderedLine = null;
            _pendingAck = true;
            if (!next.Valid)
            {
                Debug.LogWarning($"[Dialogue] {next.Property} · {next.Reason}");
                return;
            }
            // 파일과 내용 지문을 모두 검사한 뒤에만 직전 그림을 재사용한다.
            bool reuse = _dialogueSprite != null && next.ImageKey != null && next.ImageKey == _accepted?.ImageKey;
            Texture2D texture = null;
            Sprite candidate = reuse ? _dialogueSprite : null;
            var box = _box();
            bool binding = false;
            try
            {
                if (!reuse && next.Image != null)
                {
                    texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!texture.LoadImage(next.Image, true)) throw new InvalidOperationException();
                    candidate = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
                    if (candidate == null) throw new InvalidOperationException();
                }
                binding = true;
                box.ApplyProjectDialogue(candidate, next.Bottom, next.Size);
            }
            catch (Exception)
            {
                if (binding)
                {
                    try { box.ApplyProjectDialogue(_dialogueSprite, _accepted?.Bottom, _accepted?.Size); }
                    catch (Exception) { _boundBox = null; }
                }
                if (!reuse && candidate != null) Object.Destroy(candidate);
                if (texture != null) Object.Destroy(texture);
                next.Reject(binding ? "dialogue" : "image",
                    binding ? "Dialogue surface binding failed" : "Unity PNG decode failed");
                Debug.LogWarning($"[Dialogue] {next.Property} · {next.Reason}");
                return;
            }
            if (!reuse) ReleaseDialogue();
            _boundBox = box;
            _dialogueSprite = candidate;
            _accepted = next;
        }

        private void ReleaseDialogue()
        {
            if (_dialogueSprite == null) return;
            Object.Destroy(_dialogueSprite.texture);
            Object.Destroy(_dialogueSprite);
            _dialogueSprite = null;
        }

        public void Dispose() => ReleaseDialogue();
        private bool ShowingDialogue => _visible() && _boundBox != null && _boundBox.ProjectVisible;

        public void DialogueRendered(object context, TMPro.TMP_Text line)
        {
            _renderedLine = _requested == _accepted && context != null && ShowingDialogue &&
                (context is string || line == _boundBox.Line) ? context : null;
        }

        public JObject DialogueReport(object context)
        {
            bool drawn = !_pendingAck && context != null && ReferenceEquals(_renderedLine, context) &&
                _requested == _accepted && ShowingDialogue;
            _pendingAck = false;
            return _requested?.Feedback(drawn);
        }
    }
}
