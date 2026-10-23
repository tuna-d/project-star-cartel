using PrimeTween;
using StarCartel.Interaction;
using UnityEngine;

namespace StarCartel.Presentation
{
    public sealed partial class ScreenRenderer
    {
        private RectTransform _playPicture;
        private int? _playPictureId;
        private RectTransform _returningPlayPicture;
        private int? _returningPlayId;
        private bool _samePlayPicture;
        private Sequence _playLift;
        private Sequence _playReturn;
        private RectTransform _playOrigin;
        private CanvasGroup _playSourceGroup;
        private float _playSourceAlpha;
        private CanvasGroup _returnSourceGroup;
        private float _returnSourceAlpha;
        private CardDrag _playSourceDrag;
        private bool _playSourceDragEnabled;
        private CardDrag _returnSourceDrag;
        private bool _returnSourceDragEnabled;

        // Keep the departing picture outside the overlay while the next screen rebuilds its hand.
        private void PreparePlayPicture(ScreenModel screen)
        {
            _playLift.Stop();
            _playReturn.Stop();
            RestorePlaySources();
            if (_returningPlayPicture != null)
            {
                _returningPlayPicture.gameObject.SetActive(false);
                Destroy(_returningPlayPicture.gameObject);
            }
            _returningPlayPicture = null;
            _returningPlayId = null;
            _samePlayPicture = _playPictureId == screen.SelectedCard && screen.PlayOptions.Count > 0;
            _playOrigin = screen.SelectedCard.HasValue && _handCards.TryGetValue(screen.SelectedCard.Value, out var origin)
                ? origin : null;
            if (_playPicture == null) return;
            if (screen.ShowsHandoffScreen || screen.Viewer != _viewer || ReduceMotion || _samePlayPicture)
                Destroy(_playPicture.gameObject);
            else
            {
                _returningPlayPicture = _playPicture;
                _returningPlayId = _playPictureId;
                _returningPlayPicture.SetParent(zoom.transform, true);
                var explanation = _returningPlayPicture.Find("How it works");
                if (explanation != null) explanation.gameObject.SetActive(false);
            }
            _playPicture = null;
            _playPictureId = null;
        }

        private void LiftPlayPicture(RectTransform picture, RectTransform source, int id, RectTransform menu)
        {
            _playPicture = picture;
            _playPictureId = id;
            var controls = menu.gameObject.AddComponent<CanvasGroup>();
            var explanation = picture.Find("How it works");
            var destinationCentre = picture.TransformPoint(picture.rect.center);
            picture.pivot = new Vector2(0.5f, 0.5f);
            picture.position = destinationCentre;
            if (ReduceMotion) return;
            _playSourceGroup = source.GetComponent<CanvasGroup>();
            if (_playSourceGroup == null) _playSourceGroup = source.gameObject.AddComponent<CanvasGroup>();
            _playSourceAlpha = _playSourceGroup.alpha;
            _playSourceGroup.alpha = 0f;
            _playSourceDrag = source.GetComponent<CardDrag>();
            if (_playSourceDrag != null)
            {
                _playSourceDragEnabled = _playSourceDrag.enabled;
                _playSourceDrag.enabled = false;
            }
            if (_samePlayPicture) return;
            var targetPosition = picture.localPosition;
            var targetScale = picture.localScale;
            var targetRotation = picture.localRotation;
            // Match the hand card's centre and fan rotation, as the right-click zoom does.
            PlaceOverSource(picture, _playOrigin != null ? _playOrigin : source);
            picture.localRotation *= Quaternion.Euler(0f, 0f, -5f);
            controls.alpha = 0f;
            controls.interactable = controls.blocksRaycasts = false;
            if (explanation != null) explanation.gameObject.SetActive(false);
            _playLift = CardZoom.MoveCard(picture, targetPosition, targetScale, targetRotation, returning: false)
                .ChainCallback(() =>
                {
                    if (controls == null) return;
                    controls.alpha = 1f;
                    controls.interactable = controls.blocksRaycasts = true;
                    if (explanation != null) explanation.gameObject.SetActive(true);
                });
        }

        private static void PlaceOverSource(RectTransform picture, RectTransform source)
        {
            var parent = picture.parent;
            picture.localPosition = parent.InverseTransformPoint(source.TransformPoint(source.rect.center));
            picture.localScale = new Vector3(source.lossyScale.x / parent.lossyScale.x * source.rect.width / picture.rect.width,
                source.lossyScale.y / parent.lossyScale.y * source.rect.height / picture.rect.height, 1f);
            picture.localRotation = Quaternion.Inverse(parent.rotation) * source.rotation;
        }

        private void ReturnPlayPicture()
        {
            if (_returningPlayPicture == null) return;
            var picture = _returningPlayPicture;
            if (!_returningPlayId.HasValue || !_handCards.TryGetValue(_returningPlayId.Value, out var source))
            {
                Destroy(picture.gameObject);
                _returningPlayPicture = null;
                return;
            }
            var position = picture.localPosition;
            var scale = picture.localScale;
            var rotation = picture.localRotation;
            PlaceOverSource(picture, source);
            var destination = picture.localPosition;
            var destinationScale = picture.localScale;
            var destinationRotation = picture.localRotation;
            picture.localPosition = position;
            picture.localScale = scale;
            picture.localRotation = rotation;
            var sourceGroup = source.GetComponent<CanvasGroup>();
            if (sourceGroup == null) sourceGroup = source.gameObject.AddComponent<CanvasGroup>();
            var alpha = sourceGroup.alpha;
            _returnSourceGroup = sourceGroup;
            _returnSourceAlpha = alpha;
            sourceGroup.alpha = 0f;
            _returnSourceDrag = source.GetComponent<CardDrag>();
            if (_returnSourceDrag != null)
            {
                _returnSourceDragEnabled = _returnSourceDrag.enabled;
                _returnSourceDrag.enabled = false;
            }
            _playReturn = CardZoom.MoveCard(picture, destination, destinationScale, destinationRotation, returning: true)
                .ChainCallback(() =>
                {
                    if (sourceGroup != null) sourceGroup.alpha = alpha;
                    if (_returnSourceDrag != null) _returnSourceDrag.enabled = _returnSourceDragEnabled;
                    if (picture != null) Destroy(picture.gameObject);
                    _returningPlayPicture = null;
                });
        }

        private void StopPlayPicture()
        {
            _playLift.Stop();
            _playReturn.Stop();
            RestorePlaySources();
            if (_playPicture != null) Destroy(_playPicture.gameObject);
            if (_returningPlayPicture != null) Destroy(_returningPlayPicture.gameObject);
            _playPicture = _returningPlayPicture = null;
            _playPictureId = null;
        }

        private void RestorePlaySources()
        {
            if (_playSourceGroup != null) _playSourceGroup.alpha = _playSourceAlpha;
            if (_returnSourceGroup != null) _returnSourceGroup.alpha = _returnSourceAlpha;
            if (_playSourceDrag != null) _playSourceDrag.enabled = _playSourceDragEnabled;
            if (_returnSourceDrag != null) _returnSourceDrag.enabled = _returnSourceDragEnabled;
            _playSourceGroup = _returnSourceGroup = null;
            _playSourceDrag = _returnSourceDrag = null;
        }
    }
}
