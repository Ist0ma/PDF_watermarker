using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PDF_watermarker.Controls
{
    public class ResizablePictureBox : PictureBox
    {
        private bool isDragging = false;
        private bool isResizing = false;
        private Point dragStartPoint;
        private Rectangle startBounds;
        private ResizeDirection resizeDir = ResizeDirection.None;

        private const int handleSize = 10;
        private const int minSize = 10;

        private enum ResizeDirection
        {
            None, Left, Right, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight
        }

        public ResizablePictureBox()
        {
            SizeMode = PictureBoxSizeMode.Zoom;
            SetStyle(ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            resizeDir = GetResizeDirection(e.Location);
            startBounds = Bounds;
            dragStartPoint = Parent.PointToClient(MousePosition);

            if (resizeDir != ResizeDirection.None)
                isResizing = true;
            else
                isDragging = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var currentMouse = Parent.PointToClient(MousePosition);

            if (isResizing)
            {
                int dx = currentMouse.X - dragStartPoint.X;
                int dy = currentMouse.Y - dragStartPoint.Y;

                Rectangle newBounds = startBounds;

                switch (resizeDir)
                {
                    case ResizeDirection.Right:
                        newBounds.Width = Math.Max(minSize, startBounds.Width + dx);
                        break;
                    case ResizeDirection.Bottom:
                        newBounds.Height = Math.Max(minSize, startBounds.Height + dy);
                        break;
                    case ResizeDirection.BottomRight:
                        newBounds.Width = Math.Max(minSize, startBounds.Width + dx);
                        newBounds.Height = Math.Max(minSize, startBounds.Height + dy);
                        break;
                    case ResizeDirection.Left:
                        int newWidth = Math.Max(minSize, startBounds.Width - dx);
                        if (newWidth > minSize)
                        {
                            newBounds.X = startBounds.X + dx;
                            newBounds.Width = newWidth;
                        }
                        else
                        {
                            newBounds.X = startBounds.Right - minSize;
                            newBounds.Width = minSize;
                        }
                        break;
                    case ResizeDirection.Top:
                        int newHeight = Math.Max(minSize, startBounds.Height - dy);
                        if (newHeight > minSize)
                        {
                            newBounds.Y = startBounds.Y + dy;
                            newBounds.Height = newHeight;
                        }
                        else
                        {
                            newBounds.Y = startBounds.Bottom - minSize;
                            newBounds.Height = minSize;
                        }
                        break;
                    case ResizeDirection.TopLeft:
                        newWidth = Math.Max(minSize, startBounds.Width - dx);
                        newHeight = Math.Max(minSize, startBounds.Height - dy);
                        if (newWidth > minSize)
                        {
                            newBounds.X = startBounds.X + dx;
                            newBounds.Width = newWidth;
                        }
                        else
                        {
                            newBounds.X = startBounds.Right - minSize;
                            newBounds.Width = minSize;
                        }
                        if (newHeight > minSize)
                        {
                            newBounds.Y = startBounds.Y + dy;
                            newBounds.Height = newHeight;
                        }
                        else
                        {
                            newBounds.Y = startBounds.Bottom - minSize;
                            newBounds.Height = minSize;
                        }
                        break;
                    case ResizeDirection.TopRight:
                        newHeight = Math.Max(minSize, startBounds.Height - dy);
                        newBounds.Width = Math.Max(minSize, startBounds.Width + dx);
                        if (newHeight > minSize)
                        {
                            newBounds.Y = startBounds.Y + dy;
                            newBounds.Height = newHeight;
                        }
                        else
                        {
                            newBounds.Y = startBounds.Bottom - minSize;
                            newBounds.Height = minSize;
                        }
                        break;
                    case ResizeDirection.BottomLeft:
                        newWidth = Math.Max(minSize, startBounds.Width - dx);
                        newBounds.Height = Math.Max(minSize, startBounds.Height + dy);
                        if (newWidth > minSize)
                        {
                            newBounds.X = startBounds.X + dx;
                            newBounds.Width = newWidth;
                        }
                        else
                        {
                            newBounds.X = startBounds.Right - minSize;
                            newBounds.Width = minSize;
                        }
                        break;
                }

                Bounds = newBounds;
                return;
            }

            if (isDragging)
            {
                int dx = currentMouse.X - dragStartPoint.X;
                int dy = currentMouse.Y - dragStartPoint.Y;
                Left = startBounds.Left + dx;
                Top = startBounds.Top + dy;
            }
            else
            {
                var dir = GetResizeDirection(e.Location);
                Cursor = dir switch
                {
                    ResizeDirection.TopLeft or ResizeDirection.BottomRight => Cursors.SizeNWSE,
                    ResizeDirection.TopRight or ResizeDirection.BottomLeft => Cursors.SizeNESW,
                    ResizeDirection.Left or ResizeDirection.Right => Cursors.SizeWE,
                    ResizeDirection.Top or ResizeDirection.Bottom => Cursors.SizeNS,
                    _ => Cursors.SizeAll
                };
            }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            isDragging = false;
            isResizing = false;
        }

        private ResizeDirection GetResizeDirection(Point p)
        {
            bool left = false, right = false, top = false, bottom = false;

            if (Width > 2 * handleSize && Height > 2 * handleSize)
            {
                left = p.X <= handleSize;
                right = p.X >= Width - handleSize;
                top = p.Y <= handleSize;
                bottom = p.Y >= Height - handleSize;
            }
            else
            {
                float marginFactor = 0.8f;

                float rightFactor = (float)p.X / Width;
                float leftFactor = 1 - rightFactor;

                float bottomFactor = (float)p.Y / Height;
                float topFactor = 1 - bottomFactor;

                bool isHorizontal = Height <= 2 * handleSize;
                bool isVertical = Width <= 2 * handleSize;

                if (isHorizontal && isVertical)
                {
                    left = leftFactor > marginFactor;
                    right = rightFactor > marginFactor;
                    top = topFactor > marginFactor;
                    bottom = bottomFactor > marginFactor;
                }
                else
                {
                    if (isHorizontal)
                    {
                        left = p.X <= handleSize;
                        right = p.X >= Width - handleSize;
                        top = topFactor > marginFactor;
                        bottom = bottomFactor > marginFactor;
                    }
                    else
                    {
                        left = leftFactor > marginFactor;
                        right = rightFactor > marginFactor;
                        top = p.Y <= handleSize;
                        bottom = p.Y >= Height - handleSize;
                    }
                }
            }


            if (top && left) return ResizeDirection.TopLeft;
            if (top && right) return ResizeDirection.TopRight;
            if (bottom && left) return ResizeDirection.BottomLeft;
            if (bottom && right) return ResizeDirection.BottomRight;
            if (left) return ResizeDirection.Left;
            if (right) return ResizeDirection.Right;
            if (top) return ResizeDirection.Top;
            if (bottom) return ResizeDirection.Bottom;
            return ResizeDirection.None;
        }
    }
}
