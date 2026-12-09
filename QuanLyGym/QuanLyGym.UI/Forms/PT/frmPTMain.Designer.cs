namespace QuanLyGym.UI.Forms.PT
{
    partial class frmPTMain
    {
        private System.ComponentModel.IContainer components = null;

        private System.Windows.Forms.Panel pnlSidebar;
        private System.Windows.Forms.Panel pnlSidebarTop;
        private System.Windows.Forms.Panel pnlBrand;
        private System.Windows.Forms.Label lblMenuCategory;
        private System.Windows.Forms.Panel pnlMenuContainer;
        private System.Windows.Forms.Button btnMenuSchedule;
        private System.Windows.Forms.Button btnMenuClasses;
        private System.Windows.Forms.Button btnMenuRequests;
        private System.Windows.Forms.Button btnMenuMembers;
        private System.Windows.Forms.Button btnMenuPhysical;
        private System.Windows.Forms.Button btnMenuIncident;
        private System.Windows.Forms.Button btnMenuProfile;
        private System.Windows.Forms.Panel pnlSidebarBottom;
        private System.Windows.Forms.Panel pnlLogoutWrap;
        private System.Windows.Forms.Panel pnlPTProfile;
        private System.Windows.Forms.Button btnDangXuat;
        private System.Windows.Forms.Panel pnlMainArea;
        private System.Windows.Forms.Panel pnlTopHeader;
        private System.Windows.Forms.Label lblHeaderTitle;
        private System.Windows.Forms.Button btnNotificationBell;
        private System.Windows.Forms.Panel pnlMainContainer;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.pnlSidebar = new System.Windows.Forms.Panel();
            this.pnlSidebarTop = new System.Windows.Forms.Panel();
            this.pnlBrand = new System.Windows.Forms.Panel();
            this.lblMenuCategory = new System.Windows.Forms.Label();
            this.pnlMenuContainer = new System.Windows.Forms.Panel();
            this.btnMenuProfile = new System.Windows.Forms.Button();
            this.btnMenuIncident = new System.Windows.Forms.Button();
            this.btnMenuPhysical = new System.Windows.Forms.Button();
            this.btnMenuMembers = new System.Windows.Forms.Button();
            this.btnMenuRequests = new System.Windows.Forms.Button();
            this.btnMenuClasses = new System.Windows.Forms.Button();
            this.btnMenuSchedule = new System.Windows.Forms.Button();
            this.pnlSidebarBottom = new System.Windows.Forms.Panel();
            this.pnlLogoutWrap = new System.Windows.Forms.Panel();
            this.btnDangXuat = new System.Windows.Forms.Button();
            this.pnlPTProfile = new System.Windows.Forms.Panel();
            this.pnlMainArea = new System.Windows.Forms.Panel();
            this.pnlMainContainer = new System.Windows.Forms.Panel();
            this.pnlTopHeader = new System.Windows.Forms.Panel();
            this.btnNotificationBell = new System.Windows.Forms.Button();
            this.lblHeaderTitle = new System.Windows.Forms.Label();
            this.pnlSidebar.SuspendLayout();
            this.pnlSidebarTop.SuspendLayout();
            this.pnlMenuContainer.SuspendLayout();
            this.pnlSidebarBottom.SuspendLayout();
            this.pnlLogoutWrap.SuspendLayout();
            this.pnlMainArea.SuspendLayout();
            this.pnlTopHeader.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlSidebar (3-region Dock: Top / Fill / Bottom, 1px right border via Padding)
            // 
            this.pnlSidebar.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(40)))), ((int)(((byte)(46)))), ((int)(((byte)(62)))));
            this.pnlSidebar.Controls.Add(this.pnlMenuContainer);
            this.pnlSidebar.Controls.Add(this.pnlSidebarBottom);
            this.pnlSidebar.Controls.Add(this.pnlSidebarTop);
            this.pnlSidebar.Dock = System.Windows.Forms.DockStyle.Left;
            this.pnlSidebar.Location = new System.Drawing.Point(0, 0);
            this.pnlSidebar.Name = "pnlSidebar";
            this.pnlSidebar.Padding = new System.Windows.Forms.Padding(0, 0, 1, 0);
            this.pnlSidebar.Size = new System.Drawing.Size(250, 821);
            this.pnlSidebar.TabIndex = 0;
            // 
            // pnlSidebarTop
            // 
            this.pnlSidebarTop.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlSidebarTop.Controls.Add(this.lblMenuCategory);
            this.pnlSidebarTop.Controls.Add(this.pnlBrand);
            this.pnlSidebarTop.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlSidebarTop.Location = new System.Drawing.Point(0, 0);
            this.pnlSidebarTop.Name = "pnlSidebarTop";
            this.pnlSidebarTop.Size = new System.Drawing.Size(249, 96);
            this.pnlSidebarTop.TabIndex = 0;
            // 
            // pnlBrand
            // 
            this.pnlBrand.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlBrand.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlBrand.Location = new System.Drawing.Point(0, 0);
            this.pnlBrand.Name = "pnlBrand";
            this.pnlBrand.Size = new System.Drawing.Size(249, 72);
            this.pnlBrand.TabIndex = 0;
            // 
            // lblMenuCategory
            // 
            this.lblMenuCategory.AutoSize = true;
            this.lblMenuCategory.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.lblMenuCategory.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Bold);
            this.lblMenuCategory.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(162)))), ((int)(((byte)(172)))), ((int)(((byte)(192)))));
            this.lblMenuCategory.Location = new System.Drawing.Point(22, 76);
            this.lblMenuCategory.Name = "lblMenuCategory";
            this.lblMenuCategory.Size = new System.Drawing.Size(74, 13);
            this.lblMenuCategory.TabIndex = 1;
            this.lblMenuCategory.Text = "HUẤN LUYỆN";
            this.lblMenuCategory.UseMnemonic = false;
            // 
            // pnlMenuContainer (Dock.Fill, AutoScroll vertical only)
            // 
            this.pnlMenuContainer.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlMenuContainer.Controls.Add(this.btnMenuProfile);
            this.pnlMenuContainer.Controls.Add(this.btnMenuIncident);
            this.pnlMenuContainer.Controls.Add(this.btnMenuPhysical);
            this.pnlMenuContainer.Controls.Add(this.btnMenuMembers);
            this.pnlMenuContainer.Controls.Add(this.btnMenuRequests);
            this.pnlMenuContainer.Controls.Add(this.btnMenuClasses);
            this.pnlMenuContainer.Controls.Add(this.btnMenuSchedule);
            this.pnlMenuContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlMenuContainer.Location = new System.Drawing.Point(0, 96);
            this.pnlMenuContainer.Name = "pnlMenuContainer";
            this.pnlMenuContainer.Size = new System.Drawing.Size(249, 597);
            this.pnlMenuContainer.TabIndex = 1;
            // 
            // btnMenuSchedule
            // 
            this.btnMenuSchedule.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuSchedule.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuSchedule.FlatAppearance.BorderSize = 0;
            this.btnMenuSchedule.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuSchedule.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuSchedule.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuSchedule.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuSchedule.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(204)))), ((int)(((byte)(255)))), ((int)(((byte)(0)))));
            this.btnMenuSchedule.Location = new System.Drawing.Point(14, 2);
            this.btnMenuSchedule.Name = "btnMenuSchedule";
            this.btnMenuSchedule.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuSchedule.Size = new System.Drawing.Size(221, 40);
            this.btnMenuSchedule.TabIndex = 0;
            this.btnMenuSchedule.Text = "Lịch Làm Việc & Ca Tập";
            this.btnMenuSchedule.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuSchedule.UseCompatibleTextRendering = false;
            this.btnMenuSchedule.UseMnemonic = false;
            this.btnMenuSchedule.UseVisualStyleBackColor = false;
            this.btnMenuSchedule.Click += new System.EventHandler(this.btnMenuSchedule_Click);
            // 
            // btnMenuClasses
            // 
            this.btnMenuClasses.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuClasses.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuClasses.FlatAppearance.BorderSize = 0;
            this.btnMenuClasses.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuClasses.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuClasses.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuClasses.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuClasses.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuClasses.Location = new System.Drawing.Point(14, 47);
            this.btnMenuClasses.Name = "btnMenuClasses";
            this.btnMenuClasses.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuClasses.Size = new System.Drawing.Size(221, 40);
            this.btnMenuClasses.TabIndex = 1;
            this.btnMenuClasses.Text = "Lớp Phụ Trách";
            this.btnMenuClasses.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuClasses.UseCompatibleTextRendering = false;
            this.btnMenuClasses.UseMnemonic = false;
            this.btnMenuClasses.UseVisualStyleBackColor = false;
            this.btnMenuClasses.Click += new System.EventHandler(this.btnMenuClasses_Click);
            // 
            // btnMenuRequests
            // 
            this.btnMenuRequests.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuRequests.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuRequests.FlatAppearance.BorderSize = 0;
            this.btnMenuRequests.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuRequests.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuRequests.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuRequests.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuRequests.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuRequests.Location = new System.Drawing.Point(14, 92);
            this.btnMenuRequests.Name = "btnMenuRequests";
            this.btnMenuRequests.Padding = new System.Windows.Forms.Padding(12, 0, 38, 0);
            this.btnMenuRequests.Size = new System.Drawing.Size(221, 40);
            this.btnMenuRequests.TabIndex = 2;
            this.btnMenuRequests.Text = "Yêu Cầu Đặt Lịch";
            this.btnMenuRequests.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuRequests.UseCompatibleTextRendering = false;
            this.btnMenuRequests.UseMnemonic = false;
            this.btnMenuRequests.UseVisualStyleBackColor = false;
            this.btnMenuRequests.Click += new System.EventHandler(this.btnMenuRequests_Click);
            // 
            // btnMenuMembers
            // 
            this.btnMenuMembers.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuMembers.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuMembers.FlatAppearance.BorderSize = 0;
            this.btnMenuMembers.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuMembers.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuMembers.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuMembers.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuMembers.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuMembers.Location = new System.Drawing.Point(14, 137);
            this.btnMenuMembers.Name = "btnMenuMembers";
            this.btnMenuMembers.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuMembers.Size = new System.Drawing.Size(221, 40);
            this.btnMenuMembers.TabIndex = 3;
            this.btnMenuMembers.Text = "Nhật Ký Hội Viên Đã Dạy";
            this.btnMenuMembers.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuMembers.UseCompatibleTextRendering = false;
            this.btnMenuMembers.UseMnemonic = false;
            this.btnMenuMembers.UseVisualStyleBackColor = false;
            this.btnMenuMembers.Click += new System.EventHandler(this.btnMenuMembers_Click);
            // 
            // btnMenuPhysical
            // 
            this.btnMenuPhysical.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuPhysical.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuPhysical.FlatAppearance.BorderSize = 0;
            this.btnMenuPhysical.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuPhysical.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuPhysical.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuPhysical.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuPhysical.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuPhysical.Location = new System.Drawing.Point(14, 182);
            this.btnMenuPhysical.Name = "btnMenuPhysical";
            this.btnMenuPhysical.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuPhysical.Size = new System.Drawing.Size(221, 40);
            this.btnMenuPhysical.TabIndex = 4;
            this.btnMenuPhysical.Text = "Tra Cứu Chỉ Số InBody";
            this.btnMenuPhysical.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuPhysical.UseCompatibleTextRendering = false;
            this.btnMenuPhysical.UseMnemonic = false;
            this.btnMenuPhysical.UseVisualStyleBackColor = false;
            this.btnMenuPhysical.Click += new System.EventHandler(this.btnMenuPhysical_Click);
            // 
            // btnMenuIncident
            // 
            this.btnMenuIncident.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuIncident.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuIncident.FlatAppearance.BorderSize = 0;
            this.btnMenuIncident.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuIncident.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuIncident.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuIncident.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuIncident.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuIncident.Location = new System.Drawing.Point(14, 227);
            this.btnMenuIncident.Name = "btnMenuIncident";
            this.btnMenuIncident.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuIncident.Size = new System.Drawing.Size(221, 40);
            this.btnMenuIncident.TabIndex = 5;
            this.btnMenuIncident.Text = "Báo Hỏng & Phản Ánh";
            this.btnMenuIncident.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuIncident.UseCompatibleTextRendering = false;
            this.btnMenuIncident.UseMnemonic = false;
            this.btnMenuIncident.UseVisualStyleBackColor = false;
            this.btnMenuIncident.Click += new System.EventHandler(this.btnMenuIncident_Click);
            // 
            // btnMenuProfile
            // 
            this.btnMenuProfile.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnMenuProfile.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnMenuProfile.FlatAppearance.BorderSize = 0;
            this.btnMenuProfile.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(32)))), ((int)(((byte)(39)))), ((int)(((byte)(56)))));
            this.btnMenuProfile.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(26)))), ((int)(((byte)(31)))), ((int)(((byte)(44)))));
            this.btnMenuProfile.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMenuProfile.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular);
            this.btnMenuProfile.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(196)))), ((int)(((byte)(204)))), ((int)(((byte)(218)))));
            this.btnMenuProfile.Location = new System.Drawing.Point(14, 272);
            this.btnMenuProfile.Name = "btnMenuProfile";
            this.btnMenuProfile.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnMenuProfile.Size = new System.Drawing.Size(221, 40);
            this.btnMenuProfile.TabIndex = 6;
            this.btnMenuProfile.Text = "Thông Tin Cá Nhân";
            this.btnMenuProfile.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnMenuProfile.UseCompatibleTextRendering = false;
            this.btnMenuProfile.UseMnemonic = false;
            this.btnMenuProfile.UseVisualStyleBackColor = false;
            this.btnMenuProfile.Click += new System.EventHandler(this.btnMenuProfile_Click);
            // 
            // pnlSidebarBottom (Dock.Bottom: Logout above PTProfile)
            // 
            this.pnlSidebarBottom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlSidebarBottom.Controls.Add(this.pnlLogoutWrap);
            this.pnlSidebarBottom.Controls.Add(this.pnlPTProfile);
            this.pnlSidebarBottom.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlSidebarBottom.Location = new System.Drawing.Point(0, 693);
            this.pnlSidebarBottom.Name = "pnlSidebarBottom";
            this.pnlSidebarBottom.Size = new System.Drawing.Size(249, 128);
            this.pnlSidebarBottom.TabIndex = 2;
            // 
            // pnlLogoutWrap
            // 
            this.pnlLogoutWrap.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlLogoutWrap.Controls.Add(this.btnDangXuat);
            this.pnlLogoutWrap.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlLogoutWrap.Location = new System.Drawing.Point(0, 0);
            this.pnlLogoutWrap.Name = "pnlLogoutWrap";
            this.pnlLogoutWrap.Padding = new System.Windows.Forms.Padding(14, 8, 14, 6);
            this.pnlLogoutWrap.Size = new System.Drawing.Size(249, 54);
            this.pnlLogoutWrap.TabIndex = 0;
            // 
            // btnDangXuat
            // 
            this.btnDangXuat.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.btnDangXuat.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnDangXuat.Dock = System.Windows.Forms.DockStyle.Fill;
            this.btnDangXuat.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(69)))), ((int)(((byte)(39)))), ((int)(((byte)(42)))));
            this.btnDangXuat.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(60)))), ((int)(((byte)(24)))), ((int)(((byte)(27)))));
            this.btnDangXuat.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(20)))), ((int)(((byte)(23)))));
            this.btnDangXuat.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnDangXuat.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold);
            this.btnDangXuat.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(113)))), ((int)(((byte)(113)))));
            this.btnDangXuat.Location = new System.Drawing.Point(14, 8);
            this.btnDangXuat.Name = "btnDangXuat";
            this.btnDangXuat.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            this.btnDangXuat.Size = new System.Drawing.Size(221, 40);
            this.btnDangXuat.TabIndex = 0;
            this.btnDangXuat.Text = "⇥  Đăng Xuất";
            this.btnDangXuat.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this.btnDangXuat.UseCompatibleTextRendering = false;
            this.btnDangXuat.UseMnemonic = false;
            this.btnDangXuat.UseVisualStyleBackColor = false;
            this.btnDangXuat.Click += new System.EventHandler(this.btnDangXuat_Click);
            // 
            // pnlPTProfile
            // 
            this.pnlPTProfile.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(11)))), ((int)(((byte)(13)))), ((int)(((byte)(16)))));
            this.pnlPTProfile.Cursor = System.Windows.Forms.Cursors.Hand;
            this.pnlPTProfile.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.pnlPTProfile.Location = new System.Drawing.Point(0, 54);
            this.pnlPTProfile.Name = "pnlPTProfile";
            this.pnlPTProfile.Size = new System.Drawing.Size(249, 74);
            this.pnlPTProfile.TabIndex = 1;
            // 
            // pnlMainArea
            // 
            this.pnlMainArea.Controls.Add(this.pnlMainContainer);
            this.pnlMainArea.Controls.Add(this.pnlTopHeader);
            this.pnlMainArea.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlMainArea.Location = new System.Drawing.Point(250, 0);
            this.pnlMainArea.Name = "pnlMainArea";
            this.pnlMainArea.Size = new System.Drawing.Size(1134, 821);
            this.pnlMainArea.TabIndex = 1;
            // 
            // pnlMainContainer
            // 
            this.pnlMainContainer.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(17)))), ((int)(((byte)(21)))));
            this.pnlMainContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlMainContainer.Location = new System.Drawing.Point(0, 65);
            this.pnlMainContainer.Name = "pnlMainContainer";
            this.pnlMainContainer.Size = new System.Drawing.Size(1134, 756);
            this.pnlMainContainer.TabIndex = 1;
            // 
            // pnlTopHeader
            // 
            this.pnlTopHeader.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(17)))), ((int)(((byte)(21)))));
            this.pnlTopHeader.Controls.Add(this.btnNotificationBell);
            this.pnlTopHeader.Controls.Add(this.lblHeaderTitle);
            this.pnlTopHeader.Dock = System.Windows.Forms.DockStyle.Top;
            this.pnlTopHeader.Location = new System.Drawing.Point(0, 0);
            this.pnlTopHeader.Name = "pnlTopHeader";
            this.pnlTopHeader.Size = new System.Drawing.Size(1134, 65);
            this.pnlTopHeader.TabIndex = 0;
            // 
            // btnNotificationBell
            // 
            this.btnNotificationBell.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnNotificationBell.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(22)))), ((int)(((byte)(26)))), ((int)(((byte)(36)))));
            this.btnNotificationBell.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnNotificationBell.FlatAppearance.BorderSize = 0;
            this.btnNotificationBell.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnNotificationBell.Location = new System.Drawing.Point(1058, 10);
            this.btnNotificationBell.Name = "btnNotificationBell";
            this.btnNotificationBell.Size = new System.Drawing.Size(54, 46);
            this.btnNotificationBell.TabIndex = 1;
            this.btnNotificationBell.UseMnemonic = false;
            this.btnNotificationBell.UseVisualStyleBackColor = false;
            this.btnNotificationBell.Click += new System.EventHandler(this.btnNotificationBell_Click);
            // 
            // lblHeaderTitle
            // 
            this.lblHeaderTitle.AutoSize = true;
            this.lblHeaderTitle.Font = new System.Drawing.Font("Segoe UI", 13.5F, System.Drawing.FontStyle.Bold);
            this.lblHeaderTitle.ForeColor = System.Drawing.Color.White;
            this.lblHeaderTitle.Location = new System.Drawing.Point(24, 20);
            this.lblHeaderTitle.Name = "lblHeaderTitle";
            this.lblHeaderTitle.Size = new System.Drawing.Size(278, 25);
            this.lblHeaderTitle.TabIndex = 0;
            this.lblHeaderTitle.Text = "LỊCH LÀM VIỆC & BUỔI TẬP 1-1";
            this.lblHeaderTitle.UseMnemonic = false;
            // 
            // frmPTMain
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(15)))), ((int)(((byte)(17)))), ((int)(((byte)(21)))));
            this.ClientSize = new System.Drawing.Size(1384, 821);
            this.Controls.Add(this.pnlMainArea);
            this.Controls.Add(this.pnlSidebar);
            this.MinimumSize = new System.Drawing.Size(1100, 680);
            this.Name = "frmPTMain";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "Titan Gym - Trainer Suite (Hệ Thống Huấn Luyện Viên PT)";
            this.pnlSidebar.ResumeLayout(false);
            this.pnlSidebarTop.ResumeLayout(false);
            this.pnlSidebarTop.PerformLayout();
            this.pnlMenuContainer.ResumeLayout(false);
            this.pnlSidebarBottom.ResumeLayout(false);
            this.pnlLogoutWrap.ResumeLayout(false);
            this.pnlMainArea.ResumeLayout(false);
            this.pnlTopHeader.ResumeLayout(false);
            this.pnlTopHeader.PerformLayout();
            this.ResumeLayout(false);
        }
    }
}
