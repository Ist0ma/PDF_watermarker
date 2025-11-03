using PDF_watermarker.Controls;
using PDF_watermarker.Models;
using PdfSharp.Drawing;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace PDF_watermarker
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            scaleFactorX = (float)previewDpiX / (float)dpiX;
            scaleFactorY = (float)previewDpiY / (float)dpiY;

            censorshipForm = new СensorshipForm(this);
        }
        СensorshipForm censorshipForm;

        private int previewDpiX = 60;
        private int previewDpiY = 60;
        private int dpiX = 300;
        private int dpiY = 300;
        private float scaleFactorX;
        private float scaleFactorY;

        private int size = 0, xSpace = 0, ySpace = 0, row1Offset = 0, row2Offset = 0, rotation = 0;
        private int wmWidth, wmHeight;
        private Image? originalWatermark = null, cachedWatermark = null;
        private PdfiumViewer.PdfDocument? pdfDocument;
        private ImageAttributes imageAttributes = new ImageAttributes();
        public List<PageViewModel> pages = new List<PageViewModel>();
        public List<ResizablePictureBox> censorBoxes = new List<ResizablePictureBox>();

        private bool ReadyToRender => originalWatermark != null && pages.Count > 0;

        private void ChooseFileButton_Click(object sender, EventArgs e)
        {
            if (PDFOpenFileDialog.ShowDialog() != DialogResult.OK)
                return;

            LoadDocument(PDFOpenFileDialog.FileName);
        }

        private void LoadDocument(string path)
        {
            ClearDocument();
            try
            {
                pdfDocument?.Dispose();
                pdfDocument = PdfiumViewer.PdfDocument.Load(path);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"{ex.Message}");
                return;
            }
            PrintPDF();
        }

        private void PrintPDF()
        {
            int yOffset = 10;
            int maxPageWidth = 0;
            int maxPageHeight = 0;

            for (int pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
            {
                var pageSize = pdfDocument.PageSizes[pageIndex];
                int pageWidthPx = (int)(pageSize.Width * previewDpiX / 72f);
                int pageHeightPx = (int)(pageSize.Height * previewDpiY / 72f);

                if (pageWidthPx > maxPageWidth)
                    maxPageWidth = pageWidthPx;

                if (pageHeightPx > maxPageHeight)
                    maxPageHeight = pageHeightPx;

                using (var pagePreviewImage = pdfDocument.Render(pageIndex,
                                                                 pageWidthPx,
                                                                 pageHeightPx,
                                                                 previewDpiX,
                                                                 previewDpiY,
                                                                 true))
                {
                    var panel = new Panel
                    {
                        Name = $"PagePanel",
                        Size = new Size(pageWidthPx, pageHeightPx),
                        Location = new Point(10, yOffset)
                    };

                    var pb = new PictureBox
                    {
                        SizeMode = PictureBoxSizeMode.AutoSize,
                        Location = new Point(0, 0)
                    };

                    PageViewModel pvm = new PageViewModel((Image)pagePreviewImage.Clone(), pb, panel);

                    pb.Image = (Image)pagePreviewImage.Clone();
                    pb.Click += (sender, e) =>
                    {
                        FirstPageOnlyСheckBox.Checked = false;
                        pvm.Marked = !pvm.Marked;
                        Render();
                    };

                    pages.Add(pvm);
                    panel.Controls.Add(pb);
                    PDFViewerPanel.Controls.Add(panel);

                    yOffset += pageHeightPx + 30;

                    Label label = new Label
                    {
                        Name = $"PageLabel",
                        Text = $"Page {pageIndex + 1}",
                        Location = new Point(10, yOffset - 30),
                        BackColor = Color.Transparent,
                        AutoSize = true,
                        ForeColor = Color.Black,
                        Font = new Font("Arial", 10, FontStyle.Italic)
                    };
                    PDFViewerPanel.Controls.Add(label);
                }
            }

            Width = ToolsPanel.Width + maxPageWidth + 100;
            Height = maxPageHeight + 100;

            if (pages.Count > 0)
            {
                GeneralSettingsPanel.Show();
            }

            if (ReadyToRender)
            {
                SetParameters();
                WatermarkSettingsPanel.Show();

                Render();
            }
            else
            {
                WatermarkSettingsPanel.Hide();
            }
        }

        private void SetParameters()
        {
            int firstPageWidth = pages[0].OriginalImage.Width;
            int firstPageHeight = pages[0].OriginalImage.Height;

            FirstPageOnlyСheckBox.Checked = false;
            XSpaceTrackBar.Minimum = -originalWatermark.Width / 2;
            XSpaceTrackBar.Maximum = firstPageWidth;
            XSpaceNumericUpDown.Minimum = -originalWatermark.Width / 2;
            XSpaceNumericUpDown.Maximum = firstPageWidth;
            XSpaceTrackBar.LargeChange = firstPageWidth / 50;
            YSpaceTrackBar.Minimum = -originalWatermark.Height / 2;
            YSpaceTrackBar.Maximum = firstPageHeight;
            YSpaceNumericUpDown.Minimum = -originalWatermark.Height / 2;
            YSpaceNumericUpDown.Maximum = firstPageHeight;
            YSpaceTrackBar.LargeChange = firstPageHeight / 50;
            Row1OffsetTrackBar.Maximum = firstPageWidth;
            Row1OffsetNumericUpDown.Maximum = firstPageWidth;
            Row2OffsetTrackBar.Maximum = firstPageWidth;
            Row2OffsetNumericUpDown.Maximum = firstPageWidth;

            SizeTrackBar.Maximum = firstPageWidth - 1;
            SizeNumericUpDown.Maximum = firstPageWidth - 1;

            SetSize(firstPageWidth / 4, false);

            SetXSpace(firstPageWidth / 8, false);

            int maxRows = firstPageHeight / wmHeight;
            int bestRows = 1;
            int bestYSpace = 0;

            for (int rows = maxRows; rows >= 2; rows--)
            {
                int ySpace = (firstPageHeight - rows * wmHeight) / (rows - 1);
                if (ySpace > 0)
                {
                    bestRows = rows;
                    bestYSpace = ySpace;
                    break;
                }
            }

            SetYSpace(bestYSpace, false);

            SetRow1Offset(row1Offset, false);
            SetRow2Offset((wmWidth + xSpace) / 2, false);

            SetRotation(rotation, false);

            SetOpacity(30, false);
        }

        private Image GetCachedWatermark()
        {
            if (cachedWatermark != null)
                return cachedWatermark;

            cachedWatermark = ApplyOpacity(new Bitmap(originalWatermark, wmWidth, wmHeight));
            return cachedWatermark;
        }

        private Image ApplyOpacity(Image image)
        {
            int width = image.Width;
            int height = image.Height;
            Bitmap bmp = new Bitmap(width, height);

            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceOver;
                g.CompositingQuality = CompositingQuality.HighSpeed;
                g.InterpolationMode = InterpolationMode.Low;

                g.DrawImage(
                    image,
                    new Rectangle(0, 0, width, height),
                    0, 0, width, height,
                    GraphicsUnit.Pixel,
                    imageAttributes
                );
            }

            if (image != originalWatermark)
                image.Dispose();

            return bmp;
        }
        private Bitmap CreateWatermarkMask(int width, int height, Image watermarkImg)
        {
            bool hasRotation = rotation != 0 && rotation != 360;
            float halfWidth = wmWidth / 2f;
            float halfHeight = wmHeight / 2f;

            Bitmap mask = new Bitmap(width, height);

            using (Graphics g = Graphics.FromImage(mask))
            {
                g.Clear(Color.Transparent);
                g.CompositingMode = CompositingMode.SourceOver;
                g.CompositingQuality = CompositingQuality.HighSpeed;
                g.InterpolationMode = InterpolationMode.Low;
                g.PixelOffsetMode = PixelOffsetMode.HighSpeed;
                g.SmoothingMode = SmoothingMode.HighSpeed;

                for (int y = 0, row = 0; y <= height; y += wmHeight + ySpace, row++)
                {
                    int xStart = (row % 2 == 0) ? row1Offset : row2Offset;

                    for (int x = -xStart; x <= width; x += wmWidth + xSpace)
                    {
                        if (!hasRotation)
                        {
                            g.DrawImage(watermarkImg, x, y, wmWidth, wmHeight);
                            g.DrawRectangle(Pens.Red, x, y, wmWidth, wmHeight);
                        }
                        else
                        {
                            float centerX = x + halfWidth;
                            float centerY = y + halfHeight;

                            g.TranslateTransform(centerX, centerY);
                            g.RotateTransform(rotation);
                            g.TranslateTransform(-halfWidth, -halfHeight);
                            g.DrawImage(watermarkImg, 0, 0, wmWidth, wmHeight);
                            g.DrawRectangle(Pens.Red, 0, 0, wmWidth, wmHeight);
                            g.ResetTransform();
                        }
                    }
                }
            }

            return mask;
        }

        private void Render()
        {
            if (!ReadyToRender)
                return;

            Stopwatch totalSw = Stopwatch.StartNew();

            try
            {
                var watermarkImg = GetCachedWatermark();

                var pagesBySize = new Dictionary<string, List<int>>();

                for (int i = 0; i < pages.Count; i++)
                {
                    if (!pages[i].Marked)
                        continue;

                    var original = pages[i].OriginalImage;
                    string sizeKey = $"{original.Width}x{original.Height}";

                    if (!pagesBySize.ContainsKey(sizeKey))
                        pagesBySize[sizeKey] = new List<int>();

                    pagesBySize[sizeKey].Add(i);
                }

                Debug.WriteLine($"{pagesBySize.Count} unique page sizes");

                var results = new ConcurrentDictionary<int, Bitmap>();

                Parallel.ForEach(pagesBySize, group =>
                {
                    Image localWatermark;
                    lock (watermarkImg)
                    {
                        localWatermark = (Image)watermarkImg.Clone();
                    }

                    try
                    {
                        var firstPageIndex = group.Value[0];
                        var original = pages[firstPageIndex].OriginalImage;

                        using (var mask = CreateWatermarkMask(original.Width, original.Height, localWatermark))
                        {
                            foreach (var pageIndex in group.Value)
                            {
                                var page = pages[pageIndex];
                                var pageOriginal = page.OriginalImage;

                                Bitmap combined = new Bitmap(pageOriginal.Width, pageOriginal.Height);

                                using (Graphics g = Graphics.FromImage(combined))
                                {
                                    g.CompositingMode = CompositingMode.SourceOver;
                                    g.CompositingQuality = CompositingQuality.HighSpeed;
                                    g.InterpolationMode = InterpolationMode.Low;

                                    g.DrawImage(pageOriginal, 0, 0, pageOriginal.Width, pageOriginal.Height);
                                    g.DrawImage(mask, 0, 0, mask.Width, mask.Height);
                                }

                                results[pageIndex] = combined;
                            }
                        }
                    }
                    finally
                    {
                        localWatermark.Dispose();
                    }
                });

                for (int i = 0; i < pages.Count; i++)
                {
                    pages[i].PictureBox.Image?.Dispose();

                    if (results.ContainsKey(i))
                    {
                        pages[i].PictureBox.Image = results[i];
                    }
                    else if (!pages[i].Marked)
                    {
                        pages[i].PictureBox.Image = (Image)pages[i].OriginalImage.Clone();
                    }
                }
            }
            catch (Exception e)
            {
                MessageBox.Show($"Render error: {e.Message}", "Error",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                totalSw.Stop();
                Debug.WriteLine($"════════════════════════════════");
                Debug.WriteLine($"TOTAL RENDER TIME (PARALLEL): {totalSw.ElapsedMilliseconds} ms");
            }
        }

        private void SavePDFButton_Click(object sender, EventArgs e)
        {
            try
            {
                Lock();
                using (var sfd = new SaveFileDialog
                {
                    Filter = "PDF files (*.pdf)|*.pdf",
                    DefaultExt = "pdf"
                })
                {
                    if (sfd.ShowDialog() != DialogResult.OK)
                        return;
                    SavingProgressBar.Value = 0;
                    SavingProgressBar.Show();
                    SavingProgressBar.Maximum = pdfDocument.PageCount * 100;

                    using (var document = new PdfSharp.Pdf.PdfDocument())
                    {
                        for (int pageIndex = 0; pageIndex < pdfDocument.PageCount; pageIndex++)
                        {
                            var pageSize = pdfDocument.PageSizes[pageIndex];
                            int pageWidthPx = (int)(pageSize.Width * dpiX / 72);
                            int pageHeightPx = (int)(pageSize.Height * dpiY / 72);

                            using (Bitmap combined = new Bitmap(pageWidthPx, pageHeightPx))
                            using (Graphics g = Graphics.FromImage(combined))
                            {
                                #region Drawing page
                                using (var PageImage = pdfDocument.Render(pageIndex,
                                                                          pageWidthPx,
                                                                          pageHeightPx,
                                                                          dpiX,
                                                                          dpiY,
                                                                          true))
                                {
                                    g.DrawImage(PageImage,
                                            0,
                                            0,
                                            pageWidthPx,
                                            pageHeightPx);
                                }
                                #endregion

                                #region Drawing watermarks
                                if (originalWatermark != null)
                                {
                                    using (var watermark = ApplyOpacity(originalWatermark))
                                    {
                                        int wmWidth = (int)(this.wmWidth / scaleFactorX);
                                        int wmHeight = (int)(this.wmHeight / scaleFactorY);
                                        int xSpace = (int)(this.xSpace / scaleFactorX);
                                        int ySpace = (int)(this.ySpace / scaleFactorY);
                                        int row1Offset = (int)(this.row1Offset / scaleFactorX);
                                        int row2Offset = (int)(this.row2Offset / scaleFactorX);

                                        if (pages[pageIndex].Marked)
                                        {
                                            for (int y = 0, row = 0; y <= pageHeightPx; y += wmHeight + ySpace, row++)
                                            {
                                                int xStart = (row % 2 == 0) ? row1Offset : row2Offset;
                                                for (int x = -xStart; x <= pageWidthPx; x += wmWidth + xSpace)
                                                {
                                                    if (rotation == 0 || rotation == 360)
                                                    {
                                                        g.DrawImage(watermark,
                                                                    x,
                                                                    y,
                                                                    wmWidth,
                                                                    wmHeight);
                                                    }
                                                    else
                                                    {
                                                        float centerX = x + wmWidth / 2f;
                                                        float centerY = y + wmHeight / 2f;

                                                        g.TranslateTransform(centerX, centerY);
                                                        g.RotateTransform(rotation);
                                                        g.TranslateTransform(-wmWidth / 2f, -wmHeight / 2f);

                                                        g.DrawImage(watermark, 0, 0, wmWidth, wmHeight);

                                                        g.ResetTransform();
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                                #endregion

                                #region Drawing censorship boxes
                                foreach (var censor in censorBoxes)
                                {
                                    Rectangle boxScreen = censor.RectangleToScreen(censor.ClientRectangle);
                                    var pagePanel = pages[pageIndex].Panel;
                                    Rectangle panelScreen = pagePanel.RectangleToScreen(pagePanel.ClientRectangle);

                                    Rectangle intersection = Rectangle.Intersect(panelScreen, boxScreen);
                                    if (intersection.IsEmpty)
                                        continue;

                                    int relX = intersection.X - panelScreen.X;
                                    int relY = intersection.Y - panelScreen.Y;
                                    int relW = intersection.Width;
                                    int relH = intersection.Height;

                                    int fullX = (int)Math.Round(relX / scaleFactorX);
                                    int fullY = (int)Math.Round(relY / scaleFactorY);
                                    int fullW = Math.Max(1, (int)Math.Round(relW / scaleFactorX));
                                    int fullH = Math.Max(1, (int)Math.Round(relH / scaleFactorY));

                                    if (fullX < 0) { fullW += fullX; fullX = 0; }
                                    if (fullY < 0) { fullH += fullY; fullY = 0; }
                                    if (fullX + fullW > pageWidthPx) fullW = pageWidthPx - fullX;
                                    if (fullY + fullH > pageHeightPx) fullH = pageHeightPx - fullY;
                                    if (fullW <= 0 || fullH <= 0)
                                        continue;

                                    using (var brush = new SolidBrush(censor.BackColor))
                                    {
                                        g.FillRectangle(brush, fullX, fullY, fullW, fullH);
                                    }
                                }
                                #endregion

                                #region Adding combined image to document
                                var pdfPage = document.AddPage();
                                pdfPage.Width = XUnit.FromPoint(pageWidthPx * 72.0 / dpiX);
                                pdfPage.Height = XUnit.FromPoint(pageHeightPx * 72.0 / dpiY);

                                using (var xgr = XGraphics.FromPdfPage(pdfPage))
                                using (var ms = new MemoryStream())
                                {
                                    combined.Save(ms, ImageFormat.Png);
                                    ms.Position = 0;
                                    using (var ximg = XImage.FromStream(ms))
                                    {
                                        xgr.DrawImage(ximg,
                                                      0,
                                                      0,
                                                      pdfPage.Width.Point,
                                                      pdfPage.Height.Point);
                                    }
                                }
                                #endregion
                            }
                            SavingProgressBar.Value += 100;
                            SavingProgressBar.Update();
                        }
                        document.Save(sfd.FileName);
                        MessageBox.Show("PDF saved successfully.", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
            finally
            {
                SavingProgressBar.Hide();
                Unlock();
            }
        }

        private void ChooseWatermarkFileButton_Click(object sender, EventArgs e)
        {
            if (ImageOpenFileDialog.ShowDialog() != DialogResult.OK)
                return;

            LoadWatermark(ImageOpenFileDialog.FileName);
        }

        private void LoadWatermark(string path)
        {
            try
            {
                ClearWatermark();

                using (var original = Image.FromFile(path))
                    originalWatermark = (Image)original.Clone();

                WatermarkPictureBox.Image?.Dispose();
                WatermarkPictureBox.Image = originalWatermark;

                wmHeight = originalWatermark.Height * size / originalWatermark.Width;
            }
            finally
            {
                if (ReadyToRender)
                {
                    SetParameters();
                    WatermarkSettingsPanel.Show();

                    Render();
                }
                else
                {
                    WatermarkSettingsPanel.Hide();
                }
            }
        }

        private void FirstPageOnlyСheckBox_CheckedChanged(object sender, EventArgs e)
        {
            if (FirstPageOnlyСheckBox.Checked)
            {
                PDFViewerPanel.AutoScrollPosition = new Point(0, 0);

                pages[0].Marked = true;

                for (int i = 1; i < pages.Count; i++)
                    pages[i].Marked = false;
            }
            else
            {
                for (int i = 0; i < pages.Count; i++)
                    pages[i].Marked = true;
            }
            Render();
        }

        private void SyncControlValues(TrackBar trackBar, NumericUpDown numericUpDown, int value)
        {
            if (numericUpDown.Value != value)
                numericUpDown.Value = value;

            if (trackBar.Value != value)
                trackBar.Value = value;
        }

        private void OpacityTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetOpacity(OpacityTrackBar.Value);
        }

        private void SetOpacity(int opacity, bool shouldRender = true)
        {
            OpacityTrackBar.Value = opacity;
            OpacityValueLabel.Text = $"{opacity} %";

            cachedWatermark = null;

            var colorMatrix = new ColorMatrix
            {
                Matrix33 = opacity / 100f
            };

            imageAttributes.SetColorMatrix(colorMatrix,
                                           ColorMatrixFlag.Default,
                                           ColorAdjustType.Bitmap);
            if (shouldRender)
                Render();
        }

        private void SizeTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetSize(SizeTrackBar.Value);
        }

        private void SizeNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetSize((int)SizeNumericUpDown.Value);
        }

        private void SetSize(int size, bool shouldRender = true)
        {
            SyncControlValues(SizeTrackBar, SizeNumericUpDown, size);

            if (this.size != size)
            {
                this.size = size;
                wmWidth = size;
                wmHeight = originalWatermark.Height * size / originalWatermark.Width;

                if (xSpace < -wmWidth / 2)
                    SetXSpace(-wmWidth / 2, false);

                XSpaceNumericUpDown.Minimum = -wmWidth / 2;
                XSpaceTrackBar.Minimum = -wmWidth / 2;

                if (ySpace < -wmHeight / 2)
                    SetYSpace(-wmHeight / 2, false);

                YSpaceNumericUpDown.Minimum = -wmHeight / 2;
                YSpaceTrackBar.Minimum = -wmHeight / 2;

                cachedWatermark = null;
                if (shouldRender)
                    Render();
            }
        }

        private void XSpaceTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetXSpace(XSpaceTrackBar.Value);
        }

        private void XSpaceNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetXSpace((int)XSpaceNumericUpDown.Value);
        }

        private void SetXSpace(int xSpace, bool shouldRender = true)
        {
            SyncControlValues(XSpaceTrackBar, XSpaceNumericUpDown, xSpace);
            if (this.xSpace != xSpace)
            {
                this.xSpace = xSpace;
                if (shouldRender)
                    Render();
            }
        }

        private void YSpaceTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetYSpace(YSpaceTrackBar.Value);
        }

        private void YSpaceNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetYSpace((int)YSpaceNumericUpDown.Value);
        }

        private void SetYSpace(int ySpace, bool shouldRender = true)
        {
            SyncControlValues(YSpaceTrackBar, YSpaceNumericUpDown, ySpace);
            if (this.ySpace != ySpace)
            {
                this.ySpace = ySpace;
                if (shouldRender)
                    Render();
            }
        }

        private void Row1OffsetTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetRow1Offset(Row1OffsetTrackBar.Value);
        }

        private void Row1OffsetNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetRow1Offset((int)Row1OffsetNumericUpDown.Value);
        }

        private void SetRow1Offset(int row1Offset, bool shouldRender = true)
        {
            SyncControlValues(Row1OffsetTrackBar, Row1OffsetNumericUpDown, row1Offset);
            if (this.row1Offset != row1Offset)
            {
                this.row1Offset = row1Offset;
                if (shouldRender)
                    Render();
            }
        }

        private void Row2OffsetTrackBar_ValueChanged(object sender, EventArgs e)
        {
            SetRow2Offset(Row2OffsetTrackBar.Value);
        }

        private void Row2OffsetNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetRow2Offset((int)Row2OffsetNumericUpDown.Value);
        }

        private void SetRow2Offset(int row2Offset, bool shouldRender = true)
        {
            SyncControlValues(Row2OffsetTrackBar, Row2OffsetNumericUpDown, row2Offset);
            if (this.row2Offset != row2Offset)
            {
                this.row2Offset = row2Offset;

                if (shouldRender)
                    Render();
            }
        }

        private void RotationTrackBar_Scroll(object sender, EventArgs e)
        {
            SetRotation((int)RotationTrackBar.Value);
        }

        private void RotationNumericUpDown_ValueChanged(object sender, EventArgs e)
        {
            SetRotation((int)RotationNumericUpDown.Value);
        }

        private void RotationComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (RotationComboBox.SelectedItem is null)
                return;

            if (int.TryParse(RotationComboBox.SelectedItem.ToString(), out int angle))
                SetRotation(angle);
        }

        private void SetRotation(int rotation, bool shouldRender = true)
        {
            if (!RotationComboBox.Items.Contains(rotation.ToString()))
                RotationComboBox.SelectedItem = null;
            else
                RotationComboBox.SelectedItem = rotation.ToString();

            SyncControlValues(RotationTrackBar, RotationNumericUpDown, rotation);

            if (this.rotation != rotation)
            {
                this.rotation = rotation;
                if (shouldRender)
                    Render();
            }
        }

        private void Lock()
        {
            this.Enabled = false;
            this.Cursor = Cursors.WaitCursor;
        }

        private void Unlock()
        {
            this.Enabled = true;
            this.Cursor = Cursors.Default;
        }

        private void Form1_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[]? files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0)
                {
                    e.Effect = DragDropEffects.None;
                    return;
                }

                string[] allowedExtensions = { ".pdf", ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff" };

                bool isValidFile = files.Any(f => allowedExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()));

                if (isValidFile)
                {
                    e.Effect = DragDropEffects.Copy;
                    return;
                }
            }

            e.Effect = DragDropEffects.None;
        }

        private void Form1_DragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null)
                return;

            string[]? files = e.Data.GetData(DataFormats.FileDrop) as string[];

            if (files == null || files.Length == 0)
                return;

            foreach (var file in files)
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();

                if (ext == ".pdf")
                    LoadDocument(file);
                else
                    LoadWatermark(file);
            }
        }

        private void PlusButton_Click(object sender, EventArgs e)
        {
            var saved = new List<(ResizablePictureBox box, int pageIndex, Point localLoc, Size size)>();
            foreach (var cb in censorBoxes)
            {
                if (cb is null) continue;

                int pageIndex = -1;
                Point localLoc = cb.Location;

                for (int i = 0; i < pages.Count; i++)
                {
                    var panel = pages[i].Panel;
                    if (panel.Bounds.IntersectsWith(cb.Bounds))
                    {
                        pageIndex = i;
                        localLoc = new Point(cb.Location.X - panel.Location.X, cb.Location.Y - panel.Location.Y);
                        break;
                    }
                }

                saved.Add((cb, pageIndex, localLoc, cb.Size));
            }

            var oldScroll = new Point(0, -PDFViewerPanel.AutoScrollPosition.Y);

            ClearDocument();
            var oldScaleX = scaleFactorX;
            var oldScaleY = scaleFactorY;

            previewDpiX += 10;
            previewDpiY += 10;
            scaleFactorX = (float)previewDpiX / (float)dpiX;
            scaleFactorY = (float)previewDpiY / (float)dpiY;

            PrintPDF();
            Render();

            float scaleRatioX = scaleFactorX / oldScaleX;
            float scaleRatioY = scaleFactorY / oldScaleY;

            var newScroll = new Point(0, (int)Math.Round(oldScroll.Y * scaleRatioY));
            PDFViewerPanel.AutoScrollPosition = newScroll;

            foreach (var entry in saved)
            {
                var item = entry.box;
                if (item is null) continue;

                int newW = (int)Math.Round(entry.size.Width * scaleRatioX);
                int newH = (int)Math.Round(entry.size.Height * scaleRatioY);
                item.Size = new Size(Math.Max(1, newW), Math.Max(1, newH));

                if (entry.pageIndex >= 0 && entry.pageIndex < pages.Count)
                {
                    var panelLoc = pages[entry.pageIndex].Panel.Location;
                    int newX = panelLoc.X + (int)Math.Round(entry.localLoc.X * scaleRatioX);
                    int newY = panelLoc.Y + (int)Math.Round(entry.localLoc.Y * scaleRatioY);
                    item.Location = new Point(newX, newY);
                }
                else
                {
                    int newX = (int)Math.Round(entry.localLoc.X * scaleRatioX);
                    int newY = (int)Math.Round(entry.localLoc.Y * scaleRatioY);
                    item.Location = new Point(newX, newY);
                }

                item.BringToFront();
            }
        }

        private void MinusButton_Click(object sender, EventArgs e)
        {
            var saved = new List<(ResizablePictureBox box, int pageIndex, Point localLoc, Size size)>();
            foreach (var cb in censorBoxes)
            {
                if (cb is null) continue;

                int pageIndex = -1;
                Point localLoc = cb.Location;

                for (int i = 0; i < pages.Count; i++)
                {
                    var panel = pages[i].Panel;
                    if (panel.Bounds.IntersectsWith(cb.Bounds))
                    {
                        pageIndex = i;
                        localLoc = new Point(cb.Location.X - panel.Location.X, cb.Location.Y - panel.Location.Y);
                        break;
                    }
                }

                saved.Add((cb, pageIndex, localLoc, cb.Size));
            }

            var oldScroll = new Point(-PDFViewerPanel.AutoScrollPosition.X, -PDFViewerPanel.AutoScrollPosition.Y);

            ClearDocument();
            var oldScaleX = scaleFactorX;
            var oldScaleY = scaleFactorY;

            previewDpiX -= 10;
            previewDpiY -= 10;
            scaleFactorX = (float)previewDpiX / (float)dpiX;
            scaleFactorY = (float)previewDpiY / (float)dpiY;

            PrintPDF();
            Render();

            float scaleRatioX = scaleFactorX / oldScaleX;
            float scaleRatioY = scaleFactorY / oldScaleY;

            var newScroll = new Point((int)Math.Round(oldScroll.X * scaleRatioX), (int)Math.Round(oldScroll.Y * scaleRatioY));
            PDFViewerPanel.AutoScrollPosition = newScroll;

            foreach (var entry in saved)
            {
                var item = entry.box;
                if (item is null) continue;

                int newW = (int)Math.Round(entry.size.Width * scaleRatioX);
                int newH = (int)Math.Round(entry.size.Height * scaleRatioY);
                item.Size = new Size(Math.Max(1, newW), Math.Max(1, newH));

                if (entry.pageIndex >= 0 && entry.pageIndex < pages.Count)
                {
                    var panelLoc = pages[entry.pageIndex].Panel.Location;
                    int newX = panelLoc.X + (int)Math.Round(entry.localLoc.X * scaleRatioX);
                    int newY = panelLoc.Y + (int)Math.Round(entry.localLoc.Y * scaleRatioY);
                    item.Location = new Point(newX, newY);
                }
                else
                {
                    int newX = (int)Math.Round(entry.localLoc.X * scaleRatioX);
                    int newY = (int)Math.Round(entry.localLoc.Y * scaleRatioY);
                    item.Location = new Point(newX, newY);
                }

                item.BringToFront();
            }
        }

        private void ClearDocument()
        {
            foreach (var page in pages)
                page.OriginalImage.Dispose();

            pages.Clear();

            var preserved = new List<Control>();
            foreach (var cb in censorBoxes)
            {
                if (cb is not null && cb.Parent == PDFViewerPanel)
                {
                    preserved.Add(cb);
                    PDFViewerPanel.Controls.Remove(cb);
                }
            }

            for (int i = PDFViewerPanel.Controls.Count - 1; i >= 0; i--)
            {
                var ctrl = PDFViewerPanel.Controls[i];
                ctrl.Dispose();
            }
            PDFViewerPanel.Controls.Clear();

            foreach (var ctrl in preserved)
            {
                PDFViewerPanel.Controls.Add(ctrl);
                ctrl.BringToFront();
            }
        }

        private void ClearWatermark()
        {
            originalWatermark?.Dispose();
            originalWatermark = null;
            cachedWatermark?.Dispose();
            cachedWatermark = null;
            WatermarkPictureBox.Image?.Dispose();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            imageAttributes.Dispose();
            pdfDocument?.Dispose();
            ClearWatermark();
            ClearDocument();
        }

        private void СensorshipButton_Click(object sender, EventArgs e)
        {
            censorshipForm.Show();
        }
        public void AddCensorBox(int width = 100, int height = 50, int x = 0, int y = 0)
        {
            ResizablePictureBox CensorBox = new ResizablePictureBox();

            CensorBox.Name = "CensorBox";
            CensorBox.Size = new Size(width, height);
            CensorBox.BackColor = censorshipForm.colorDialog1.Color;
            CensorBox.Location = new Point(x, y);
            PDFViewerPanel.Controls.Add(CensorBox);
            CensorBox.BringToFront();

            System.Windows.Forms.Timer resizeTimer = null;
            System.Windows.Forms.Timer moveTimer = null;

            CensorBox.Resize += (s, e) =>
            {
                if (resizeTimer != null)
                {
                    resizeTimer.Stop();
                    resizeTimer.Dispose();
                }

                resizeTimer = new System.Windows.Forms.Timer { Interval = 100 };
                resizeTimer.Tick += (sender, args) =>
                {
                    resizeTimer.Stop();
                    resizeTimer.Dispose();
                    resizeTimer = null;

                    if (censorshipForm.Visible)
                        censorshipForm.UpdateCensorBoxItem((ResizablePictureBox)s);
                };
                resizeTimer.Start();
            };

            CensorBox.Move += (s, e) =>
            {
                if (moveTimer != null)
                {
                    moveTimer.Stop();
                    moveTimer.Dispose();
                }

                moveTimer = new System.Windows.Forms.Timer { Interval = 100 };
                moveTimer.Tick += (sender, args) =>
                {
                    moveTimer.Stop();
                    moveTimer.Dispose();
                    moveTimer = null;

                    if (censorshipForm.Visible)
                        censorshipForm.UpdateCensorBoxItem((ResizablePictureBox)s);
                };
                moveTimer.Start();
            };

            CensorBox.ContextMenuStrip = contextMenuStrip1;

            censorBoxes.Add(CensorBox);

            if (censorshipForm.Visible)
                censorshipForm.RefreshCensorBoxList();
        }

        private void copyToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (sender is ToolStripItem item && item.Owner is ContextMenuStrip cms)
            {
                var box = cms.SourceControl as ResizablePictureBox;
                if (box == null) return;
                AddCensorBox(box.Width, box.Height, box.Location.X + 10, box.Location.Y + 10);
            }
        }

        private void deleteToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (sender is ToolStripItem item && item.Owner is ContextMenuStrip cms)
            {
                var box = cms.SourceControl as ResizablePictureBox;
                if (box == null) return;
                PDFViewerPanel.Controls.Remove(box);
                censorBoxes.Remove(box);
                box.Dispose();

                if (censorshipForm.Visible)
                    censorshipForm.RefreshCensorBoxList();
            }
        }
    }
}
