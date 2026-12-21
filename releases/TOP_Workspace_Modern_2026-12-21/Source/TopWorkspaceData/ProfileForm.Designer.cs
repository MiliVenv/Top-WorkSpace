using System.Drawing;
using System.Windows.Forms;

namespace TopWorkspace.Data
{
    partial class ProfileForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            labelLogin = new Label();
            textBoxLogin = new TextBox();
            labelFullName = new Label();
            textBoxFullName = new TextBox();
            labelEmail = new Label();
            textBoxEmail = new TextBox();
            labelPhone = new Label();
            textBoxPhone = new TextBox();
            labelDepartment = new Label();
            comboBoxDepartment = new ComboBox();
            labelPosition = new Label();
            comboBoxPosition = new ComboBox();
            labelStatus = new Label();
            labelRoles = new Label();
            labelTeams = new Label();
            labelPhoto = new Label();
            pictureBoxPhoto = new PictureBox();
            buttonSave = new Button();
            buttonClose = new Button();
            ((System.ComponentModel.ISupportInitialize)pictureBoxPhoto).BeginInit();
            SuspendLayout();
            // 
            // labelLogin
            // 
            labelLogin.AutoSize = true;
            labelLogin.Location = new Point(24, 25);
            labelLogin.Name = "labelLogin";
            labelLogin.Size = new Size(58, 20);
            labelLogin.TabIndex = 0;
            labelLogin.Text = "Логин:";
            // 
            // textBoxLogin
            // 
            textBoxLogin.Location = new Point(160, 22);
            textBoxLogin.Name = "textBoxLogin";
            textBoxLogin.ReadOnly = true;
            textBoxLogin.Size = new Size(470, 27);
            textBoxLogin.TabIndex = 1;
            // 
            // labelFullName
            // 
            labelFullName.AutoSize = true;
            labelFullName.Location = new Point(24, 67);
            labelFullName.Name = "labelFullName";
            labelFullName.Size = new Size(47, 20);
            labelFullName.TabIndex = 2;
            labelFullName.Text = "ФИО:";
            // 
            // textBoxFullName
            // 
            textBoxFullName.Location = new Point(160, 64);
            textBoxFullName.Name = "textBoxFullName";
            textBoxFullName.Size = new Size(470, 27);
            textBoxFullName.TabIndex = 3;
            // 
            // labelEmail
            // 
            labelEmail.AutoSize = true;
            labelEmail.Location = new Point(24, 109);
            labelEmail.Name = "labelEmail";
            labelEmail.Size = new Size(55, 20);
            labelEmail.TabIndex = 4;
            labelEmail.Text = "Email:";
            // 
            // textBoxEmail
            // 
            textBoxEmail.Location = new Point(160, 106);
            textBoxEmail.Name = "textBoxEmail";
            textBoxEmail.Size = new Size(470, 27);
            textBoxEmail.TabIndex = 5;
            // 
            // labelPhone
            // 
            labelPhone.AutoSize = true;
            labelPhone.Location = new Point(24, 151);
            labelPhone.Name = "labelPhone";
            labelPhone.Size = new Size(72, 20);
            labelPhone.TabIndex = 6;
            labelPhone.Text = "Телефон:";
            // 
            // textBoxPhone
            // 
            textBoxPhone.Location = new Point(160, 148);
            textBoxPhone.Name = "textBoxPhone";
            textBoxPhone.Size = new Size(470, 27);
            textBoxPhone.TabIndex = 7;
            // 
            // labelDepartment
            // 
            labelDepartment.AutoSize = true;
            labelDepartment.Location = new Point(24, 193);
            labelDepartment.Name = "labelDepartment";
            labelDepartment.Size = new Size(115, 20);
            labelDepartment.TabIndex = 8;
            labelDepartment.Text = "Подразделение:";
            // 
            // comboBoxDepartment
            // 
            comboBoxDepartment.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBoxDepartment.FormattingEnabled = true;
            comboBoxDepartment.Location = new Point(160, 190);
            comboBoxDepartment.Name = "comboBoxDepartment";
            comboBoxDepartment.Size = new Size(470, 28);
            comboBoxDepartment.TabIndex = 9;
            // 
            // labelPosition
            // 
            labelPosition.AutoSize = true;
            labelPosition.Location = new Point(24, 235);
            labelPosition.Name = "labelPosition";
            labelPosition.Size = new Size(95, 20);
            labelPosition.TabIndex = 10;
            labelPosition.Text = "Должность:";
            // 
            // comboBoxPosition
            // 
            comboBoxPosition.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBoxPosition.FormattingEnabled = true;
            comboBoxPosition.Location = new Point(160, 232);
            comboBoxPosition.Name = "comboBoxPosition";
            comboBoxPosition.Size = new Size(470, 28);
            comboBoxPosition.TabIndex = 11;
            // 
            // labelStatus
            // 
            labelStatus.AutoSize = true;
            labelStatus.Location = new Point(24, 285);
            labelStatus.Name = "labelStatus";
            labelStatus.Size = new Size(80, 20);
            labelStatus.TabIndex = 12;
            labelStatus.Text = "Статус:";
            // 
            // labelRoles
            // 
            labelRoles.AutoSize = true;
            labelRoles.Location = new Point(24, 320);
            labelRoles.Name = "labelRoles";
            labelRoles.Size = new Size(70, 20);
            labelRoles.TabIndex = 13;
            labelRoles.Text = "Роли: —";
            // 
            // labelTeams
            // 
            labelTeams.AutoSize = true;
            labelTeams.Location = new Point(24, 355);
            labelTeams.Name = "labelTeams";
            labelTeams.Size = new Size(95, 20);
            labelTeams.TabIndex = 14;
            labelTeams.Text = "Команды: —";
            // 
            // labelPhoto
            // 
            labelPhoto.AutoSize = true;
            labelPhoto.Location = new Point(24, 405);
            labelPhoto.Name = "labelPhoto";
            labelPhoto.Size = new Size(85, 20);
            labelPhoto.TabIndex = 15;
            labelPhoto.Text = "Фото: нет";
            // 
            // pictureBoxPhoto
            // 
            pictureBoxPhoto.BackColor = Color.White;
            pictureBoxPhoto.BorderStyle = BorderStyle.FixedSingle;
            pictureBoxPhoto.Location = new Point(160, 395);
            pictureBoxPhoto.Name = "pictureBoxPhoto";
            pictureBoxPhoto.Size = new Size(160, 160);
            pictureBoxPhoto.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBoxPhoto.TabIndex = 16;
            pictureBoxPhoto.TabStop = false;
            // 
            // buttonSave
            // 
            buttonSave.Location = new Point(390, 572);
            buttonSave.Name = "buttonSave";
            buttonSave.Size = new Size(115, 36);
            buttonSave.TabIndex = 17;
            buttonSave.Text = "Сохранить";
            buttonSave.UseVisualStyleBackColor = true;
            buttonSave.Click += buttonSave_Click;
            // 
            // buttonClose
            // 
            buttonClose.Location = new Point(515, 572);
            buttonClose.Name = "buttonClose";
            buttonClose.Size = new Size(115, 36);
            buttonClose.TabIndex = 18;
            buttonClose.Text = "Закрыть";
            buttonClose.UseVisualStyleBackColor = true;
            buttonClose.Click += buttonClose_Click;
            // 
            // ProfileForm
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(660, 630);
            Controls.Add(buttonClose);
            Controls.Add(buttonSave);
            Controls.Add(pictureBoxPhoto);
            Controls.Add(labelPhoto);
            Controls.Add(labelTeams);
            Controls.Add(labelRoles);
            Controls.Add(labelStatus);
            Controls.Add(comboBoxPosition);
            Controls.Add(labelPosition);
            Controls.Add(comboBoxDepartment);
            Controls.Add(labelDepartment);
            Controls.Add(textBoxPhone);
            Controls.Add(labelPhone);
            Controls.Add(textBoxEmail);
            Controls.Add(labelEmail);
            Controls.Add(textBoxFullName);
            Controls.Add(labelFullName);
            Controls.Add(textBoxLogin);
            Controls.Add(labelLogin);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "ProfileForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "Профиль";
            ((System.ComponentModel.ISupportInitialize)pictureBoxPhoto).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Label labelLogin = null!;
        private TextBox textBoxLogin = null!;
        private Label labelFullName = null!;
        private TextBox textBoxFullName = null!;
        private Label labelEmail = null!;
        private TextBox textBoxEmail = null!;
        private Label labelPhone = null!;
        private TextBox textBoxPhone = null!;
        private Label labelDepartment = null!;
        private ComboBox comboBoxDepartment = null!;
        private Label labelPosition = null!;
        private ComboBox comboBoxPosition = null!;
        private Label labelStatus = null!;
        private Label labelRoles = null!;
        private Label labelTeams = null!;
        private Label labelPhoto = null!;
        private PictureBox pictureBoxPhoto = null!;
        private Button buttonSave = null!;
        private Button buttonClose = null!;
    }
}
