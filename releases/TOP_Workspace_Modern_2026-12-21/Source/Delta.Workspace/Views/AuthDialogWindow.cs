using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using TopWorkspace.Data;

namespace Delta.Workspace.Views;

public sealed class AuthDialogWindow : Window
{
	private readonly WorkspaceAccessContext workspace;

	public bool IsAuthenticated { get; private set; }

	public AuthDialogWindow(WorkspaceAccessContext workspace)
	{
		this.workspace = workspace;
		Title = "TOP Workspace — Авторизация и регистрация";
		Width = 460;
		Height = 470;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		ResizeMode = ResizeMode.NoResize;

		var tabs = new TabControl { Margin = new Thickness(12) };
		tabs.Items.Add(new TabItem { Header = "Вход в систему", Content = BuildLoginTab() });
		tabs.Items.Add(new TabItem { Header = "Регистрация (Сотрудник)", Content = BuildRegisterTab() });

		Content = tabs;
	}

	private UIElement BuildLoginTab()
	{
		var panel = new StackPanel { Margin = new Thickness(16) };
		panel.Children.Add(new TextBlock { Text = "Вход в TOP Workspace", FontSize = 18, FontWeight = FontWeights.SemiBold });
		panel.Children.Add(new TextBlock
		{
			Text = "Тестовые аккаунты: admin / Pass123, ivanov / Pass123, petrova / Pass123",
			Foreground = System.Windows.Media.Brushes.DimGray,
			Margin = new Thickness(0, 4, 0, 14),
			TextWrapping = TextWrapping.Wrap
		});

		panel.Children.Add(new TextBlock { Text = "Логин:" });
		var loginBox = new TextBox { Margin = new Thickness(0, 4, 0, 10), Padding = new Thickness(6), Text = "admin" };
		panel.Children.Add(loginBox);

		panel.Children.Add(new TextBlock { Text = "Пароль:" });
		var passwordBox = new PasswordBox { Margin = new Thickness(0, 4, 0, 16), Padding = new Thickness(6) };
		panel.Children.Add(passwordBox);

		var loginBtn = new Button { Content = "Войти", Padding = new Thickness(10, 8, 10, 8), IsDefault = true };
		loginBtn.Click += async (_, _) =>
		{
			loginBtn.IsEnabled = false;
			try
			{
				await workspace.Session.LoginAsync(loginBox.Text, passwordBox.Password);
				IsAuthenticated = true;
				DialogResult = true;
				Close();
			}
			catch (ServiceException ex)
			{
				Delta.Workspace.WorkspaceDialog.Show(this, ex.Message, "Ошибка входа", MessageBoxButton.OK, MessageBoxImage.Warning);
			}
			catch (Exception ex)
			{
				Delta.Workspace.WorkspaceDialog.Show(this, ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
			}
			finally
			{
				loginBtn.IsEnabled = true;
			}
		};
		panel.Children.Add(loginBtn);

		return panel;
	}

	private UIElement BuildRegisterTab()
	{
		var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
		var panel = new StackPanel { Margin = new Thickness(16) };

		panel.Children.Add(new TextBlock
		{
			Text = "Самостоятельная регистрация (назначается роль «Сотрудник»)",
			Foreground = System.Windows.Media.Brushes.DimGray,
			Margin = new Thickness(0, 0, 0, 10),
			TextWrapping = TextWrapping.Wrap
		});

		var loginBox = AddLabeledTextBox(panel, "Логин (от 3 символов):");
		var passBox = AddLabeledPasswordBox(panel, "Пароль (от 6 символов):");
		var confirmBox = AddLabeledPasswordBox(panel, "Повторите пароль:");
		var fullNameBox = AddLabeledTextBox(panel, "ФИО:");
		var emailBox = AddLabeledTextBox(panel, "Email:");
		var phoneBox = AddLabeledTextBox(panel, "Телефон (необязательно):");

		var departments = workspace.DbContext.Departments.AsNoTracking().OrderBy(d => d.DepartmentId).ToList();
		var positions = workspace.DbContext.Positions.AsNoTracking().OrderBy(p => p.PositionId).ToList();

		panel.Children.Add(new TextBlock { Text = "Подразделение:" });
		var depCombo = new ComboBox
		{
			ItemsSource = departments,
			DisplayMemberPath = "Name",
			SelectedValuePath = "DepartmentId",
			Margin = new Thickness(0, 4, 0, 8)
		};
		panel.Children.Add(depCombo);

		panel.Children.Add(new TextBlock { Text = "Должность:" });
		var posCombo = new ComboBox
		{
			ItemsSource = positions,
			DisplayMemberPath = "Name",
			SelectedValuePath = "PositionId",
			Margin = new Thickness(0, 4, 0, 14)
		};
		panel.Children.Add(posCombo);

		var regBtn = new Button { Content = "Зарегистрироваться и войти", Padding = new Thickness(10, 8, 10, 8) };
		regBtn.Click += async (_, _) =>
		{
			regBtn.IsEnabled = false;
			try
			{
				if (!string.Equals(passBox.Password, confirmBox.Password, StringComparison.Ordinal))
				{
					throw new ServiceException("Пароль и подтверждение не совпадают.");
				}

				var req = new RegisterUserRequest
				{
					Login = loginBox.Text,
					Password = passBox.Password,
					FullName = fullNameBox.Text,
					Email = emailBox.Text,
					Phone = phoneBox.Text,
					DepartmentId = depCombo.SelectedValue is int d ? d : null,
					PositionId = posCombo.SelectedValue is int p ? p : null,
					Roles = new[] { "Сотрудник" }
				};

				await workspace.Users.RegisterAsync(null, req);
				await workspace.Session.LoginAsync(req.Login, passBox.Password);
				IsAuthenticated = true;
				DialogResult = true;
				Close();
			}
			catch (ServiceException ex)
			{
				Delta.Workspace.WorkspaceDialog.Show(this, ex.Message, "Ошибка регистрации", MessageBoxButton.OK, MessageBoxImage.Warning);
			}
			catch (Exception ex)
			{
				Delta.Workspace.WorkspaceDialog.Show(this, ex.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
			}
			finally
			{
				regBtn.IsEnabled = true;
			}
		};
		panel.Children.Add(regBtn);

		scroll.Content = panel;
		return scroll;
	}

	private static TextBox AddLabeledTextBox(Panel parent, string label)
	{
		parent.Children.Add(new TextBlock { Text = label });
		var tb = new TextBox { Margin = new Thickness(0, 3, 0, 8), Padding = new Thickness(5) };
		parent.Children.Add(tb);
		return tb;
	}

	private static PasswordBox AddLabeledPasswordBox(Panel parent, string label)
	{
		parent.Children.Add(new TextBlock { Text = label });
		var pb = new PasswordBox { Margin = new Thickness(0, 3, 0, 8), Padding = new Thickness(5) };
		parent.Children.Add(pb);
		return pb;
	}
}
