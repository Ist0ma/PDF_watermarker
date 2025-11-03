private void PlusButton_Click(object sender, EventArgs e)
{
    ClearDocument();
    previewDpiX += 10;
    previewDpiY += 10;
    var oldScaleX = scaleFactorX;
    var oldScaleY = scaleFactorY;
    scaleFactorX = (float)previewDpiX / (float)dpiX;
    scaleFactorY = (float)previewDpiY / (float)dpiY;

    // new = old * (newScale / oldScale)
    float scaleRatioX = scaleFactorX / oldScaleX;
    float scaleRatioY = scaleFactorY / oldScaleY;

    foreach (var item in censorBoxes)
    {
        int newX = (int)Math.Round(item.Location.X * scaleRatioX);
        int newY = (int)Math.Round(item.Location.Y * scaleRatioY);

        // Optionally scale the size of the censor box as well
        int newW = (int)Math.Round(item.Width * scaleRatioX);
        int newH = (int)Math.Round(item.Height * scaleRatioY);

        item.Location = new Point(newX, newY);
        item.Size = new Size(Math.Max(1, newW), Math.Max(1, newH));
    }
    PrintPDF();
    Render();
}