using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.EntityFrameworkCore;

namespace TopWorkspace.Data
{
    // Форма профиля: просмотр и редактирование данных пользователя из базы
    public partial class ProfileForm : Form
    {
        private readonly AppDbContext? context;
        private readonly UserService? service;
        private readonly UserSession? session;
        private readonly bool editMode;

        public int? UserId { get; set; }
        public string Login { get; private set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public int? DepartmentId { get; set; }
        public int? PositionId { get; set; }
        public string? DepartmentName { get; private set; }
        public string? PositionName { get; private set; }
        public AccountStatus Status { get; private set; }
        public string RolesText { get; private set; } = string.Empty;
        public string TeamsText { get; private set; } = string.Empty;

        public byte[]? PhotoData { get; private set; }
        public string? PhotoContentType { get; private set; }
        public bool HasPhoto => PhotoData != null && PhotoData.Length > 0;

        private bool photoChanged;

        // Пустая форма без привязки к базе — используется дизайнером и консольным режимом
        public ProfileForm()
        {
            InitializeComponent();
        }

        // Форма профиля, открываемая из меню
        public ProfileForm(AppDbContext context, UserService service, UserSession session, bool editMode)
            : this()
        {
            this.context = context;
            this.service = service;
            this.session = session;
            this.editMode = editMode;

            Text = editMode ? "Редактирование профиля" : "Мой профиль";
            if (!editMode)
            {
                AcceptButton = buttonClose;
            }
            Load += ProfileForm_Load;
        }

        private async void ProfileForm_Load(object? sender, EventArgs e)
        {
            if (service == null || session?.UserId == null)
            {
                return;
            }

            try
            {
                await LoadAsync(service, session.UserId.Value);
                BindToControls();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Не удалось загрузить профиль: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        // Заполняет элементы формы данными, прочитанными из базы
        private void BindToControls()
        {
            textBoxLogin.Text = Login;
            textBoxFullName.Text = FullName;
            textBoxEmail.Text = Email;
            textBoxPhone.Text = Phone ?? string.Empty;
            labelStatus.Text = $"Статус: {(Status == AccountStatus.Active ? "активна" : "заблокирована")}";
            labelRoles.Text = $"Роли: {(RolesText.Length == 0 ? "—" : RolesText)}";
            labelTeams.Text = $"Команды: {(TeamsText.Length == 0 ? "—" : TeamsText)}";

            if (context != null)
            {
                comboBoxDepartment.DisplayMember = "Name";
                comboBoxDepartment.ValueMember = "DepartmentId";
                comboBoxDepartment.DataSource = context.Departments.AsNoTracking().OrderBy(d => d.DepartmentId).ToList();
                if (DepartmentId == null)
                {
                    comboBoxDepartment.SelectedIndex = -1;
                }
                else
                {
                    comboBoxDepartment.SelectedValue = DepartmentId.Value;
                }

                comboBoxPosition.DisplayMember = "Name";
                comboBoxPosition.ValueMember = "PositionId";
                comboBoxPosition.DataSource = context.Positions.AsNoTracking().OrderBy(p => p.PositionId).ToList();
                if (PositionId == null)
                {
                    comboBoxPosition.SelectedIndex = -1;
                }
                else
                {
                    comboBoxPosition.SelectedValue = PositionId.Value;
                }
            }

            textBoxFullName.ReadOnly = !editMode;
            textBoxEmail.ReadOnly = !editMode;
            textBoxPhone.ReadOnly = !editMode;
            comboBoxDepartment.Enabled = editMode;
            comboBoxPosition.Enabled = editMode;
            buttonSave.Visible = editMode;

            if (HasPhoto && PhotoData != null)
            {
                labelPhoto.Text = $"Фото: {PhotoContentType}, {PhotoData.Length} байт";
                try
                {
                    using MemoryStream stream = new(PhotoData);
                    pictureBoxPhoto.Image?.Dispose();
                    pictureBoxPhoto.Image = Image.FromStream(stream);
                }
                catch (Exception)
                {
                    pictureBoxPhoto.Image?.Dispose();
                    pictureBoxPhoto.Image = null;
                }
            }
            else
            {
                labelPhoto.Text = "Фото: нет";
                pictureBoxPhoto.Image?.Dispose();
                pictureBoxPhoto.Image = null;
            }
        }

        private async void buttonSave_Click(object? sender, EventArgs e)
        {
            if (service == null || session?.UserId == null)
            {
                return;
            }

            FullName = textBoxFullName.Text;
            Email = textBoxEmail.Text;
            Phone = textBoxPhone.Text;
            DepartmentId = comboBoxDepartment.SelectedValue is int departmentId ? departmentId : null;
            PositionId = comboBoxPosition.SelectedValue is int positionId ? positionId : null;

            try
            {
                int actorId = session.UserId.Value;
                await SaveAsync(service, actorId, UserId ?? actorId);
                await session.RefreshAsync();
                MessageBox.Show(this, "Профиль сохранён.", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (ServiceException ex)
            {
                MessageBox.Show(this, ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Не удалось сохранить профиль: {ex.Message}", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void buttonClose_Click(object? sender, EventArgs e)
        {
            Close();
        }

        // Пустая форма профиля без данных пользователя
        public static ProfileForm CreateEmpty()
        {
            return new ProfileForm();
        }

        // Заполняет форму текущими данными пользователя и его фото из базы
        public async Task LoadAsync(UserService service, int userId)
        {
            User user = await service.GetUserAsync(userId)
                ?? throw new ServiceException("Пользователь не найден.");
            UserPhoto? photo = await service.GetPhotoAsync(userId);

            UserId = user.UserId;
            Login = user.Login;
            FullName = user.FullName;
            Email = user.Email;
            Phone = user.Phone;
            DepartmentId = user.DepartmentId;
            PositionId = user.PositionId;
            DepartmentName = user.Department?.Name;
            PositionName = user.Position?.Name;
            Status = user.Status;
            RolesText = string.Join(", ", user.UserRoles.Select(ur => ur.Role?.Name ?? string.Empty));
            TeamsText = string.Join(", ", user.TeamMembers.Select(tm => tm.Team?.Name ?? string.Empty));
            PhotoData = photo?.Data;
            PhotoContentType = photo?.ContentType;
            photoChanged = false;
        }

        // Проверяет обязательные поля перед сохранением профиля
        public new void Validate()
        {
            FullName = (FullName ?? string.Empty).Trim();
            Email = (Email ?? string.Empty).Trim();
            Phone = string.IsNullOrWhiteSpace(Phone) ? null : Phone.Trim();

            if (FullName.Length == 0)
            {
                throw new ServiceException("Укажите ФИО.");
            }
            if (FullName.Length > 150)
            {
                throw new ServiceException("ФИО не должно превышать 150 символов.");
            }
            if (Email.Length == 0)
            {
                throw new ServiceException("Укажите email.");
            }
            if (Email.Length > 150 || !Email.Contains('@') || !Email.Contains('.'))
            {
                throw new ServiceException("Некорректный email.");
            }
        }

        // Сохраняет форму своего профиля в базу
        public Task SaveAsync(UserService service, int userId)
        {
            return SaveAsync(service, userId, userId);
        }

        // Сохраняет форму: данные профиля, подразделение/должность и фото (если оно выбрано)
        public async Task SaveAsync(UserService service, int actorId, int userId)
        {
            Validate();
            await service.UpdateProfileAsync(actorId, userId, FullName, Email, Phone, DepartmentId, PositionId);

            if (photoChanged && HasPhoto)
            {
                await service.SetPhotoAsync(actorId, userId, PhotoData!, PhotoContentType ?? "image/png");
            }
        }

        // Показывает заполненную форму профиля в консоли
        public async Task ShowAsync(UserService service, int userId)
        {
            await LoadAsync(service, userId);

            string photoInfo = HasPhoto ? $"{PhotoContentType}, {PhotoData!.Length} байт" : "нет";

            Console.WriteLine();
            ColorConsole.Write(ConsoleColor.Cyan, "Форма профиля:");
            Console.WriteLine($"Логин: {Login}");
            Console.WriteLine($"ФИО: {FullName}");
            Console.WriteLine($"Статус: {(Status == AccountStatus.Active ? "активна" : "заблокирована")}");
            Console.WriteLine($"Должность: {PositionName ?? "—"}");
            Console.WriteLine($"Подразделение: {DepartmentName ?? "—"}");
            Console.WriteLine($"Email: {Email}");
            Console.WriteLine($"Телефон: {Phone ?? "—"}");
            Console.WriteLine($"Роли: {(RolesText.Length == 0 ? "—" : RolesText)}");
            Console.WriteLine($"Команды: {(TeamsText.Length == 0 ? "—" : TeamsText)}");
            Console.WriteLine($"Фото: {photoInfo}");
        }

        // Консольное редактирование профиля — оставлено для совместимости
        public async Task OpenAsync(AppDbContext context, UserService service, UserSession session)
        {
            await LoadAsync(service, session.UserId!.Value);

            List<Department> departments = await context.Departments.AsNoTracking().OrderBy(d => d.DepartmentId).ToListAsync();
            List<Position> positions = await context.Positions.AsNoTracking().OrderBy(p => p.PositionId).ToListAsync();
            Console.WriteLine($"Подразделения: {string.Join(", ", departments.Select(d => $"{d.DepartmentId} — {d.Name}"))}");
            Console.WriteLine($"Должности: {string.Join(", ", positions.Select(p => $"{p.PositionId} — {p.Name}"))}");

            while (true)
            {
                string fullNameInput = ReadString($"ФИО [{FullName}]: ").Trim();
                if (fullNameInput.Length > 0)
                {
                    FullName = fullNameInput;
                }
                if (FullName.Length > 0)
                {
                    break;
                }
                ColorConsole.WriteLine(ConsoleColor.Yellow, "ФИО обязательно для заполнения.");
            }

            while (true)
            {
                string emailInput = ReadString($"Email [{Email}]: ").Trim();
                if (emailInput.Length > 0)
                {
                    Email = emailInput;
                }
                if (Email.Length > 0)
                {
                    break;
                }
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Email обязателен для заполнения.");
            }

            string phoneInput = ReadString($"Телефон [{Phone ?? "нет"}] (Enter — оставить, «-» — убрать): ").Trim();
            if (phoneInput == "-")
            {
                Phone = null;
            }
            else if (phoneInput.Length > 0)
            {
                Phone = phoneInput;
            }

            DepartmentId = ReadProfileInt(
                $"ID подразделения [{DepartmentId?.ToString() ?? "нет"}] (Enter — оставить, «-» — убрать): ",
                DepartmentId);
            PositionId = ReadProfileInt(
                $"ID должности [{PositionId?.ToString() ?? "нет"}] (Enter — оставить, «-» — убрать): ",
                PositionId);

            string photoInfo = HasPhoto ? $"{PhotoContentType}, {PhotoData!.Length} байт" : "нет";
            string photoInput = ReadString($"Путь к фото (JPEG/PNG) [{photoInfo}] (Enter — оставить): ").Trim().Trim('"');
            if (photoInput.Length > 0)
            {
                SetPhotoFromFile(photoInput);
            }

            int actorId = session.UserId!.Value;
            await SaveAsync(service, actorId, UserId ?? actorId);
            await session.RefreshAsync();
            ColorConsole.WriteLine(ConsoleColor.Green, "Профиль сохранён.");
        }

        // Читает файл фото и проверяет формат и размер до сохранения
        private void SetPhotoFromFile(string path)
        {
            if (!File.Exists(path))
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Файл не найден, фото не изменено.");
                return;
            }

            string extension = Path.GetExtension(path).ToLowerInvariant();
            string contentType;
            if (extension == ".jpg" || extension == ".jpeg")
            {
                contentType = "image/jpeg";
            }
            else if (extension == ".png")
            {
                contentType = "image/png";
            }
            else
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Допустимые форматы фото: JPEG и PNG.");
                return;
            }

            byte[] data = File.ReadAllBytes(path);
            if (data.Length == 0)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Файл фото пуст.");
                return;
            }
            if (data.Length > UserService.MaxPhotoBytes)
            {
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Фото больше 2 МБ.");
                return;
            }

            PhotoData = data;
            PhotoContentType = contentType;
            photoChanged = true;
        }

        // Чтение строки из консоли; при завершении ввода сообщаем об ошибке
        private static string ReadString(string prompt)
        {
            Console.Write(prompt);
            string? value = Console.ReadLine();
            if (value == null)
            {
                throw new ServiceException("Ввод завершён.");
            }
            return value;
        }

        // Чтение ID для профиля: Enter оставляет старое значение, «-» очищает поле
        private static int? ReadProfileInt(string prompt, int? currentValue)
        {
            while (true)
            {
                string value = ReadString(prompt).Trim();
                if (value.Length == 0)
                {
                    return currentValue;
                }
                if (value == "-")
                {
                    return null;
                }
                if (int.TryParse(value, out int result))
                {
                    return result;
                }
                ColorConsole.WriteLine(ConsoleColor.Yellow, "Введите ID, «-» для очистки или оставьте строку пустой.");
            }
        }
    }
}
