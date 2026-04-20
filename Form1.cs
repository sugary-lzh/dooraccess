using System;
using System.Data;
using System.Data.SQLite;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Emgu.CV;
using Emgu.CV.Structure;

namespace dooraccess
{
    public partial class Form1 : Form
    {
        private PictureBox picCamera;
        private Label lblStatus;
        private Button btnStart;
        private Button btnRegister;
        private Button btnQuery;
        private DataGridView dataGridView1;

        private Capture capture;
        private bool isRunning;

        public Form1()
        {
            CreateMyControls();
            SQLiteHelper.InitDB();
            Directory.CreateDirectory("FaceImages");
        }

        private void CreateMyControls()
        {
            this.Text = "门禁人脸识别系统";
            this.Size = new Size(900, 600);

            picCamera = new PictureBox();
            picCamera.Location = new Point(10, 10);
            picCamera.Size = new Size(640, 480);
            picCamera.BorderStyle = BorderStyle.FixedSingle;
            picCamera.SizeMode = PictureBoxSizeMode.StretchImage;
            this.Controls.Add(picCamera);

            lblStatus = new Label();
            lblStatus.Location = new Point(10, 500);
            lblStatus.Size = new Size(400, 20);
            lblStatus.Text = "就绪";
            this.Controls.Add(lblStatus);

            btnStart = new Button();
            btnStart.Location = new Point(660, 10);
            btnStart.Size = new Size(180, 40);
            btnStart.Text = "开启摄像头";
            btnStart.Click += btnStart_Click;
            this.Controls.Add(btnStart);

            btnRegister = new Button();
            btnRegister.Location = new Point(660, 60);
            btnRegister.Size = new Size(180, 40);
            btnRegister.Text = "人脸注册";
            btnRegister.Click += btnRegister_Click;
            this.Controls.Add(btnRegister);

            btnQuery = new Button();
            btnQuery.Location = new Point(660, 110);
            btnQuery.Size = new Size(180, 40);
            btnQuery.Text = "查询记录";
            btnQuery.Click += btnQuery_Click;
            this.Controls.Add(btnQuery);

            dataGridView1 = new DataGridView();
            dataGridView1.Location = new Point(660, 160);
            dataGridView1.Size = new Size(180, 330);
            this.Controls.Add(dataGridView1);
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            if (capture == null)
                capture = new Capture(0);

            isRunning = true;
            Application.Idle += ProcessFrame;
            lblStatus.Text = "摄像头已启动，等待识别...";
        }

        private void ProcessFrame(object sender, EventArgs e)
        {
            if (!isRunning) return;

            using (Mat frameMat = capture.QueryFrame())
            {
                if (frameMat == null) return;

                using (Image<Bgr, byte> frame = frameMat.ToImage<Bgr, byte>())
                {
                    Rectangle faceRect = FaceHelper.Detect(frame);
                    if (faceRect != Rectangle.Empty)
                    {
                        frame.Draw(faceRect, new Bgr(Color.Red), 2);
                        using (Image<Bgr, byte> currentFace = FaceHelper.Crop(frame, faceRect))
                        {
                            AutoCheck(currentFace);
                        }
                    }

                    if (picCamera.Image != null)
                        picCamera.Image.Dispose();

                    picCamera.Image = frame.ToBitmap();
                }
            }
        }

        private void AutoCheck(Image<Bgr, byte> currentFace)
        {
            isRunning = false;
            double maxSim = 0;
            string name = "", dept = "";
            int perm = 0;

            DataTable dt = SQLiteHelper.Query("SELECT * FROM Users");
            foreach (DataRow row in dt.Rows)
            {
                string path = row["FacePath"].ToString();
                if (!File.Exists(path)) continue;

                using (Image<Bgr, byte> dbFace = new Image<Bgr, byte>(path))
                {
                    double sim = FaceHelper.Compare(currentFace, dbFace);
                    if (sim > maxSim)
                    {
                        maxSim = sim;
                        name = row["UserName"].ToString();
                        dept = row["Department"].ToString();
                        perm = int.Parse(row["Permission"].ToString());
                    }
                }
            }

            string result;
            if (maxSim > 0.8)
            {
                if (perm == 1)
                {
                    result = "通行成功";
                    lblStatus.Text = $"✅ {name}({dept}) 通行成功，门已开启";
                    MessageBox.Show("门已开启！");
                }
                else
                {
                    result = "无权限";
                    lblStatus.Text = $"❌ {name} 无权限";
                }
            }
            else
            {
                result = "非法用户";
                lblStatus.Text = "❌ 未识别到授权用户";
            }

            SQLiteHelper.Execute(
                "INSERT INTO Records(UserName, Department, Result, CreateTime) VALUES (@n, @d, @r, @t)",
                new SQLiteParameter("@n", name),
                new SQLiteParameter("@d", dept),
                new SQLiteParameter("@r", result),
                new SQLiteParameter("@t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
            );

            System.Threading.Thread.Sleep(2000);
            isRunning = true;
        }

        private void btnRegister_Click(object sender, EventArgs e)
        {
            if (capture == null)
            {
                MessageBox.Show("请先开启摄像头！");
                return;
            }

            using (Mat frameMat = capture.QueryFrame())
            {
                if (frameMat == null) return;

                using (Image<Bgr, byte> frame = frameMat.ToImage<Bgr, byte>())
                {
                    Rectangle faceRect = FaceHelper.Detect(frame);
                    if (faceRect == Rectangle.Empty)
                    {
                        MessageBox.Show("未检测到人脸！");
                        return;
                    }

                    string name = Prompt("输入姓名：");
                    if (string.IsNullOrWhiteSpace(name)) return;

                    string dept = Prompt("输入部门：");
                    if (string.IsNullOrWhiteSpace(dept)) return;

                    string permStr = Prompt("权限 1=允许 0=禁止：");
                    if (!int.TryParse(permStr, out int perm))
                    {
                        MessageBox.Show("输入错误！");
                        return;
                    }

                    string facePath = $"FaceImages/{Guid.NewGuid()}.jpg";
                    using (Image<Bgr, byte> faceImg = FaceHelper.Crop(frame, faceRect))
                    {
                        faceImg.Save(facePath);
                    }

                    SQLiteHelper.Execute(
                        "INSERT INTO Users(UserName, Department, FacePath, Permission) VALUES (@n, @d, @p, @a)",
                        new SQLiteParameter("@n", name),
                        new SQLiteParameter("@d", dept),
                        new SQLiteParameter("@p", facePath),
                        new SQLiteParameter("@a", perm)
                    );

                    MessageBox.Show("注册成功！");
                }
            }
        }

        private void btnQuery_Click(object sender, EventArgs e)
        {
            dataGridView1.DataSource = SQLiteHelper.Query("SELECT * FROM Records ORDER BY CreateTime DESC");
        }

        private string Prompt(string message)
        {
            Form prompt = new Form() { Width = 300, Height = 150, Text = "输入", StartPosition = FormStartPosition.CenterParent };
            Label lab = new Label() { Left = 20, Top = 20, Text = message, Width = 250 };
            TextBox txt = new TextBox() { Left = 20, Top = 50, Width = 250 };
            Button btn = new Button() { Text = "确定", Left = 180, Top = 80, DialogResult = DialogResult.OK };
            prompt.Controls.Add(lab); prompt.Controls.Add(txt); prompt.Controls.Add(btn);
            prompt.AcceptButton = btn;
            return prompt.ShowDialog() == DialogResult.OK ? txt.Text.Trim() : "";
        }
    }
}