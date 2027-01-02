namespace FluentWinUI.Core;

public sealed partial class RenderScene
{
    private PointerGesture _pointerGesture;

    internal bool RoutesTouchToGesture(float x, float y) => _pointerGesture.Active && _pointerGesture.AcceptsMotion(x, y);

    private struct PointerGesture
    {
        private static readonly TimeSpan VelocityWindow = TimeSpan.FromMilliseconds(100);
        private readonly RenderNode _node;
        private readonly TimeProvider _clock;
        private readonly ulong _token;
        private readonly float _startX;
        private readonly float _startY;
        private float _sampleX;
        private float _sampleY;
        private long _sampleTime;
        private float _velocityX;
        private float _velocityY;
        private readonly PlaneState? _cube;
        private readonly double _turnX, _turnY;
        private bool _dragging;
        private bool _swiping;

        public PointerGesture(RenderNode node, float x, float y, TimeProvider clock, ulong token)
        {
            _node = node;
            _clock = clock;
            _token = token;
            _startX = _sampleX = x;
            _startY = _sampleY = y;
            _sampleTime = clock.GetTimestamp();
            if (node.CanDragRotate)
            {
                _cube = node.Geometry!;
                _turnX = _cube.TurnX;
                _turnY = _cube.TurnY;
            }
        }

        public readonly bool Active => _node is not null;

        public bool AcceptsMotion(float x, float y)
        {
            if (!TryDelta(_startX, _startY, x, y, out float dx, out float dy)) return false;
            return _cube is not null || _dragging ||
                _node.DragSource is not null || _swiping || MatchesDragAxis(dx, dy) || FindSwipe(dx, dy) is not null;
        }

        public bool Move(RenderScene scene, float x, float y, ElementPointerPosition position)
        {
            if (!Track(x, y, position, out var motion) || !_dragging)
                return false;

            if (_node.DragSource is not null) return scene.MoveDrop(_node, _token, x, y);
            if (_cube is not null) Rotate(scene, motion);
            else _node.Drag!.Move(motion);
            return true;
        }

        public bool Release(RenderScene scene, float x, float y, ElementPointerPosition position, ulong interaction)
        {
            if (!Track(x, y, position, out var motion))
            {
                Cancel(scene);
                return true;
            }
            if (_dragging && _node.DragSource is not null)
            {
                scene.FinishPointerDrop(_node, _token, x, y, interaction);
                return true;
            }
            if (_dragging && _cube is not null)
            {
                Rotate(scene, motion);
                return true;
            }
            if (_dragging)
                _node.Drag!.End?.Invoke(motion);
            if (interaction != scene._pointerInteractionVersion)
                return true;
            if (scene.TryGetVisibleBox(_node, out _) && scene.IsEnabled(_node) &&
                FindSwipe(motion.DeltaX, motion.DeltaY) is { } swipe &&
                Distance(motion.DeltaX, motion.DeltaY) >= swipe.MinimumDistance)
            {
                swipe.Action();
            }
            return _dragging || _swiping;
        }

        // Screen DIPs measured from press, independent of face changes and event frequency.
        private readonly void Rotate(RenderScene scene, DragGesture motion) =>
            scene.SetCubeRotation(_cube!, _turnX - motion.DeltaY * .5, _turnY + motion.DeltaX * .5);

        public readonly void Cancel(RenderScene scene)
        {
            if (!_dragging) return;
            if (_node.DragSource is not null) { scene.CancelDropSession(_node, _token); return; }
            if (_cube is not null) scene.SetCubeRotation(_cube, _turnX, _turnY);
            else _node.Drag!.Cancel?.Invoke();
        }

        // Store scene coordinates through capture. A plane may have moved between samples.
        private readonly bool TryDelta(float fromX, float fromY, float x, float y, out float dx, out float dy)
        {
            dx = dy = 0;
            if (_node.HasProjection &&
                (!_node.TryUnproject(fromX, fromY, out fromX, out fromY) ||
                 !_node.TryUnproject(x, y, out x, out y))) return false;
            dx = Position((double)x - fromX);
            dy = Position((double)y - fromY);
            return true;
        }

        private bool Track(float x, float y, ElementPointerPosition position, out DragGesture motion)
        {
            motion = default;
            if (!TryDelta(_startX, _startY, x, y, out float dx, out float dy)) return false;
            float distance = Distance(dx, dy);
            _dragging |= _node.DragSource is { } source ? distance >= source.Threshold :
                _cube is not null ? distance >= 8 :
                _node.Drag is { } drag && distance >= drag.Threshold && MatchesDragAxis(dx, dy);
            _swiping |= FindSwipe(dx, dy) is { } swipe && distance >= Math.Min(8, swipe.MinimumDistance);

            long now = _clock.GetTimestamp();
            TimeSpan elapsed = _clock.GetElapsedTime(_sampleTime, now);
            if (elapsed > VelocityWindow)
                _velocityX = _velocityY = 0;
            if ((x != _sampleX || y != _sampleY) && elapsed > TimeSpan.Zero)
            {
                if (elapsed <= VelocityWindow &&
                    TryDelta(_sampleX, _sampleY, x, y, out float sampleDx, out float sampleDy))
                {
                    _velocityX = Position(sampleDx / elapsed.TotalSeconds);
                    _velocityY = Position(sampleDy / elapsed.TotalSeconds);
                }
                else _velocityX = _velocityY = 0;
                _sampleX = x;
                _sampleY = y;
                _sampleTime = now;
            }

            motion = new(dx, dy, _velocityX, _velocityY, position);
            return true;
        }

        private bool MatchesDragAxis(float dx, float dy) => _node.Drag?.Axis switch
        {
            DragAxis.Any => true,
            DragAxis.Horizontal => Math.Abs(dx) > Math.Abs(dy),
            DragAxis.Vertical => Math.Abs(dy) > Math.Abs(dx),
            _ => false
        };

        private SwipeBinding? FindSwipe(float dx, float dy)
        {
            if (_node.Swipes.Length == 0 || Math.Abs(dx) == Math.Abs(dy))
                return null;

            var direction = Math.Abs(dx) > Math.Abs(dy)
                ? (dx < 0 ? SwipeDirection.Left : SwipeDirection.Right)
                : (dy < 0 ? SwipeDirection.Up : SwipeDirection.Down);
            foreach (var swipe in _node.Swipes)
            {
                if (swipe.Direction == direction)
                    return swipe;
            }
            return null;
        }

        private static float Distance(float dx, float dy) => Math.Max(Math.Abs(dx), Math.Abs(dy));
    }
}
