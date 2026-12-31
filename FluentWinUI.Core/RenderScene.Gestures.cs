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
        private readonly float _startX;
        private readonly float _startY;
        private float _sampleX;
        private float _sampleY;
        private long _sampleTime;
        private float _velocityX;
        private float _velocityY;
        private bool _dragging;
        private bool _swiping;

        public PointerGesture(RenderNode node, float x, float y, TimeProvider clock)
        {
            _node = node;
            _clock = clock;
            _startX = _sampleX = x;
            _startY = _sampleY = y;
            _sampleTime = clock.GetTimestamp();
        }

        public readonly bool Active => _node is not null;

        public bool AcceptsMotion(float x, float y)
        {
            float dx = Position((double)x - _startX);
            float dy = Position((double)y - _startY);
            return _dragging || _swiping || MatchesDragAxis(dx, dy) || FindSwipe(dx, dy) is not null;
        }

        public bool Move(float x, float y, ElementPointerPosition position)
        {
            var motion = Track(x, y, position);
            if (!_dragging)
                return false;

            _node.Drag!.Move(motion);
            return true;
        }

        public bool Release(RenderScene scene, float x, float y, ElementPointerPosition position)
        {
            var motion = Track(x, y, position);
            if (_dragging)
                _node.Drag!.End?.Invoke(motion);
            if (scene.TryGetVisibleBox(_node, out _) && scene.IsEnabled(_node) &&
                FindSwipe(motion.DeltaX, motion.DeltaY) is { } swipe &&
                Distance(motion.DeltaX, motion.DeltaY) >= swipe.MinimumDistance)
            {
                swipe.Action();
            }
            return _dragging || _swiping;
        }

        public void Cancel()
        {
            if (_dragging)
                _node.Drag!.Cancel?.Invoke();
        }

        private DragGesture Track(float x, float y, ElementPointerPosition position)
        {
            float dx = Position((double)x - _startX);
            float dy = Position((double)y - _startY);
            float distance = Distance(dx, dy);
            _dragging |= _node.Drag is { } drag && distance >= drag.Threshold && MatchesDragAxis(dx, dy);
            _swiping |= FindSwipe(dx, dy) is { } swipe && distance >= Math.Min(8, swipe.MinimumDistance);

            long now = _clock.GetTimestamp();
            TimeSpan elapsed = _clock.GetElapsedTime(_sampleTime, now);
            if (elapsed > VelocityWindow)
                _velocityX = _velocityY = 0;
            if ((x != _sampleX || y != _sampleY) && elapsed > TimeSpan.Zero)
            {
                if (elapsed <= VelocityWindow)
                {
                    _velocityX = Position(((double)x - _sampleX) / elapsed.TotalSeconds);
                    _velocityY = Position(((double)y - _sampleY) / elapsed.TotalSeconds);
                }
                _sampleX = x;
                _sampleY = y;
                _sampleTime = now;
            }

            return new(dx, dy, _velocityX, _velocityY, position);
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
