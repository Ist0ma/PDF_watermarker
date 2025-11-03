using Cyotek.Windows.Forms;
using PDF_watermarker.Controls;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PDF_watermarker
{
    public partial class СensorshipForm : Form
    {
        Form1 Form1;
        private ListBox listBoxCensorBoxes;
        private Button btnDeleteSelected;
        private Button btnScrollTo;
        private bool isUpdating = false;

        public СensorshipForm(Form1 form1)
        {
            InitializeComponent();
            pictureBox1.BackColor = colorDialog1.Color = Properties.Settings.Default.Color;
            Form1 = form1;

            InitializeCensorBoxList();
        }

        private void InitializeCensorBoxList()
        {
            listBoxCensorBoxes = new ListBox
            {
                Location = new Point(10, 80),
                Size = new Size(260, 200),
                SelectionMode = SelectionMode.One
            };
            listBoxCensorBoxes.SelectedIndexChanged += ListBoxCensorBoxes_SelectedIndexChanged;
            this.Controls.Add(listBoxCensorBoxes);

            btnDeleteSelected = new Button
            {
                Text = "Delete Selected",
                Location = new Point(10, 290),
                Size = new Size(125, 30)
            };
            btnDeleteSelected.Click += BtnDeleteSelected_Click;
            this.Controls.Add(btnDeleteSelected);

            btnScrollTo = new Button
            {
                Text = "Scroll To",
                Location = new Point(145, 290),
                Size = new Size(125, 30)
            };
            btnScrollTo.Click += BtnScrollTo_Click;
            this.Controls.Add(btnScrollTo);

            Label lblList = new Label
            {
                Text = "Censor Boxes:",
                Location = new Point(10, 60),
                AutoSize = true
            };
            this.Controls.Add(lblList);
        }

        public void RefreshCensorBoxList()
        {
            if (isUpdating) return;

            isUpdating = true;
            try
            {
                int selectedIndex = listBoxCensorBoxes.SelectedIndex;
                listBoxCensorBoxes.BeginUpdate();
                listBoxCensorBoxes.Items.Clear();

                for (int i = 0; i < Form1.censorBoxes.Count; i++)
                {
                    var box = Form1.censorBoxes[i];
                    if (box != null)
                    {
                        string pageInfo = GetPageInfo(box);
                        listBoxCensorBoxes.Items.Add($"Box {i + 1}: {box.Bounds.Width}x{box.Bounds.Height} {pageInfo}");
                    }
                }

                listBoxCensorBoxes.EndUpdate();

                if (selectedIndex >= 0 && selectedIndex < listBoxCensorBoxes.Items.Count)
                    listBoxCensorBoxes.SelectedIndex = selectedIndex;
            }
            finally
            {
                isUpdating = false;
            }
        }

        public void UpdateCensorBoxItem(ResizablePictureBox box)
        {
            if (isUpdating || !this.Visible) return;

            int index = Form1.censorBoxes.IndexOf(box);
            if (index >= 0 && index < listBoxCensorBoxes.Items.Count)
            {
                isUpdating = true;
                try
                {
                    string pageInfo = GetPageInfo(box);
                    string newText = $"Box {index + 1}: {box.Bounds.Width}x{box.Bounds.Height} {pageInfo}";

                    if (listBoxCensorBoxes.Items[index].ToString() != newText)
                    {
                        int selectedIndex = listBoxCensorBoxes.SelectedIndex;
                        listBoxCensorBoxes.Items[index] = newText;
                        if (selectedIndex == index)
                            listBoxCensorBoxes.SelectedIndex = index;
                    }
                }
                finally
                {
                    isUpdating = false;
                }
            }
        }

        private string GetPageInfo(ResizablePictureBox box)
        {
            for (int i = 0; i < Form1.pages.Count; i++)
            {
                var panel = Form1.pages[i].Panel;
                Rectangle boxScreen = box.RectangleToScreen(box.ClientRectangle);
                Rectangle panelScreen = panel.RectangleToScreen(panel.ClientRectangle);

                if (Rectangle.Intersect(panelScreen, boxScreen) != Rectangle.Empty)
                {
                    return $"(Page {i + 1})";
                }
            }
            return "(No page)";
        }

        private void ListBoxCensorBoxes_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (listBoxCensorBoxes.SelectedIndex >= 0 &&
                listBoxCensorBoxes.SelectedIndex < Form1.censorBoxes.Count)
            {
                var selectedBox = Form1.censorBoxes[listBoxCensorBoxes.SelectedIndex];
                selectedBox?.Focus();
            }
        }

        private void BtnDeleteSelected_Click(object sender, EventArgs e)
        {
            if (listBoxCensorBoxes.SelectedIndex >= 0 &&
                listBoxCensorBoxes.SelectedIndex < Form1.censorBoxes.Count)
            {
                var boxToRemove = Form1.censorBoxes[listBoxCensorBoxes.SelectedIndex];

                if (boxToRemove != null)
                {
                    Form1.PDFViewerPanel.Controls.Remove(boxToRemove);
                    Form1.censorBoxes.Remove(boxToRemove);
                    boxToRemove.Dispose();

                    RefreshCensorBoxList();
                }
            }
        }

        private void BtnScrollTo_Click(object sender, EventArgs e)
        {
            if (listBoxCensorBoxes.SelectedIndex >= 0 &&
                listBoxCensorBoxes.SelectedIndex < Form1.censorBoxes.Count)
            {
                var selectedBox = Form1.censorBoxes[listBoxCensorBoxes.SelectedIndex];

                if (selectedBox != null)
                {
                    Point boxLocation = selectedBox.Location;

                    Point currentScroll = Form1.PDFViewerPanel.AutoScrollPosition;

                    int newScrollX = boxLocation.X - (Form1.PDFViewerPanel.ClientSize.Width / 2) + (selectedBox.Width / 2);
                    int newScrollY = boxLocation.Y - (Form1.PDFViewerPanel.ClientSize.Height / 2) + (selectedBox.Height / 2);

                    newScrollX = Math.Max(0, Math.Min(newScrollX, Form1.PDFViewerPanel.AutoScrollMinSize.Width - Form1.PDFViewerPanel.ClientSize.Width));
                    newScrollY = Math.Max(0, Math.Min(newScrollY, Form1.PDFViewerPanel.AutoScrollMinSize.Height - Form1.PDFViewerPanel.ClientSize.Height));

                    Form1.PDFViewerPanel.AutoScrollPosition = new Point(newScrollX, newScrollY);

                    selectedBox.Focus();
                    selectedBox.BringToFront();
                }
            }
        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {
            if (colorDialog1.ShowDialog() == DialogResult.OK)
            {
                Properties.Settings.Default.Color = colorDialog1.Color;
                Properties.Settings.Default.Save();

                pictureBox1.BackColor = colorDialog1.Color;

                foreach (ResizablePictureBox box in Form1.censorBoxes)
                {
                    box.BackColor = colorDialog1.Color;
                }
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            Form1.AddCensorBox();
            RefreshCensorBoxList();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (this.Visible)
            {
                RefreshCensorBoxList();
            }
        }
    }
}