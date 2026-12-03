using UnityEngine;
using UnityEngine.UI;
using RU = Csound.Unity.Utilities.RemapUtils;

namespace Csound.Unity.Samples.GranularSynthesis.Partikkel
{
    /// <summary>Maps a cube's horizontal position to one or two Csound channels.</summary>
    public class ParameterSetter : MonoBehaviour
    {
        #region Fields
        private const string XAxisColor = "#FF886C";
        private const string ZAxisColor = "#64D8FF";

        [Tooltip("The world canvas to be used for the caption")]
        [SerializeField] private Canvas _captionCanvas;
        [Tooltip("The caption inside the above canvas")]
        [SerializeField] private Text _caption;
        [Tooltip("How much the canvas will be scaled based on player distance")]
        [SerializeField] private Vector2 _canvasScaleRange = new Vector2(.01f, 1.25f);
        [Tooltip("How much the canvas will be vertically placed based on player distance")]
        [SerializeField] private Vector2 _canvasPosRange = new Vector2(1f, 2.25f);
        [Tooltip("How much force will be applied to repel another ParameterSetter, when colliding")]
        [SerializeField] private float _posCorrectionForce = 0.1f;

        private CsoundUnity _csound;
        private CsoundChannelController _xChan;
        private CsoundChannelController _zChan;
        private Vector2 _minPos;
        private Vector2 _maxPos;
        private Vector3 _lastPos;
        private GameObject _player;
        #endregion

        #region Public API
        /// <summary>Binds the channels and movement limits, then places the cube at the current channel values.</summary>
        public void Init(CsoundUnity csound, GameObject player, CsoundChannelController xChannel, CsoundChannelController zChannel, Vector2 minPos, Vector2 maxPos)
        {
            this._csound = csound;
            this._xChan = xChannel;
            this._zChan = zChannel;
            this._minPos = minPos;
            this._maxPos = maxPos;
            UpdateCaption(xChannel.value, zChannel?.value ?? 0);
            this.name = $"x: {xChannel.channel} - z: {(zChannel != null ? zChannel.channel : string.Empty)}";
            var xPos = RU.Remap(xChannel.value, xChannel.min, xChannel.max, minPos.x, maxPos.x);
            var zPos = zChannel != null ? RU.Remap(zChannel.value, zChannel.min, zChannel.max, minPos.y, maxPos.y) : 0;
            this.transform.position = new Vector3(xPos, this.transform.localScale.y / 2, zPos);
            this._player = player;
            var color = Random.ColorHSV(0, 1, 1, 1, 1, 1, 1, 1);
            this.GetComponent<MeshRenderer>().material.color = color;
            this._caption.transform.parent.GetComponent<Image>().color = color;
            CreateAxis("X", Vector3.right, XAxisColor);
            if (zChannel != null) CreateAxis("Z", Vector3.forward, ZAxisColor);
            RemapCanvas(_player.transform.position);
            _lastPos = transform.position;
        }
        #endregion

        #region Unity Messages
        void Update()
        {
            // Destruction order is not guaranteed: both can go before this cube does.
            if (_player == null || _csound == null) return;

            if (transform.position != _lastPos)
            {
                _lastPos = transform.position;
                var pos = this.transform.position;
                var valX = RU.Remap(pos.x, _minPos.x, _maxPos.x, _xChan.min, _xChan.max, true);
                _csound.SetChannel(_xChan.channel, valX);
                var valZ = 0f;
                if (_zChan != null)
                {
                    valZ = RU.Remap(pos.z, _minPos.y, _maxPos.y, _zChan.min, _zChan.max, true);
                    _csound.SetChannel(_zChan.channel, valZ);
                }
                UpdateCaption(valX, valZ);
            }
            RemapCanvas(_player.transform.position);
        }

        private void OnCollisionStay(Collision collision)
        {
            // if colliding with another ParameterSetter push it away
            if (collision.transform.GetComponent<ParameterSetter>() != null)
            {
                collision.rigidbody.AddForce(new Vector3(_posCorrectionForce, 0, _posCorrectionForce));
            }
        }
        #endregion

        #region Private Helpers
        private void CreateAxis(string label, Vector3 direction, string htmlColor)
        {
            var axis = new GameObject($"{label} axis");
            axis.transform.SetParent(transform, false);
            axis.transform.localPosition = Vector3.down * 0.43f;

            var line = axis.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = Graphic.defaultGraphicMaterial;
            ColorUtility.TryParseHtmlString(htmlColor, out var color);
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = 0.12f;

            var tip = direction * 1.7f;
            var arrowBase = tip - direction * 0.32f;
            var wing = Vector3.Cross(Vector3.up, direction) * 0.16f;
            line.positionCount = 5;
            line.SetPositions(new[] { -tip, tip, arrowBase + wing, arrowBase - wing, tip });
        }

        private void UpdateCaption(float xValue, float zValue)
        {
            _caption.text = $"<color={XAxisColor}>X</color>: {_xChan.channel}: {xValue:0.00}";
            if (_zChan != null)
                _caption.text += $"\n<color={ZAxisColor}>Z</color>: {_zChan.channel}: {zValue:0.00}";
        }

        private void RemapCanvas(Vector3 _playerPos)
        {
            this._captionCanvas.transform.LookAt(_playerPos);
            var dist = Vector3.Distance(this._caption.transform.position, _playerPos);
            var remap = RU.Remap(dist, 0, Vector3.Distance(_minPos, _maxPos), _canvasScaleRange.x, _canvasScaleRange.y);
            this._captionCanvas.transform.localScale = new Vector3(-remap, remap, 1);
            var remapPos = RU.Remap(dist, 0, Vector3.Distance(_minPos, _maxPos), _canvasPosRange.x, _canvasPosRange.y);
            var curPos = this._captionCanvas.transform.localPosition;
            this._captionCanvas.transform.localPosition = new Vector3(curPos.x, remapPos, curPos.z);
        }
        #endregion
    }
}
