using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Mosslight.Core.Services;
using Mosslight.Core.Services.Auth;
using Mosslight.Core.Settings;

namespace Mosslight.Desktop.Views;

public partial class AccountsView : UserControl
{
    private readonly Session _session;
    private readonly Action<string> _setStatus;
    private readonly Action _back;
    private Account? _selected;

    public AccountsView(Session session, Action back, Action<string> setStatus)
    {
        _session = session;
        _setStatus = setStatus;
        _back = back;
        InitializeComponent();
        Fill();
    }

    private void Fill()
    {
        AccountList.Items.Clear();
        foreach (var account in _session.Services.Accounts.All)
        {
            var isCurrent = _session.Services.Accounts.Current is { } current
                            && string.Equals(current.Name, account.Name, StringComparison.Ordinal);
            AccountList.Items.Add(new ListBoxItem
            {
                Tag = account,
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = account.Name + (isCurrent ? "（当前）" : string.Empty),
                            FontSize = 14,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = new SolidColorBrush(Color.Parse("#EDF3EA")),
                        },
                        new TextBlock
                        {
                            Text = account.Kind switch
                            {
                                AccountKind.Offline => "离线档案",
                                AccountKind.ThirdParty => "第三方（LittleSkin）",
                                _ => "微软账户",
                            },
                            FontSize = 11,
                            Foreground = new SolidColorBrush(Color.Parse("#7C8A7A")),
                        },
                    },
                },
            });
        }

        Hint.Text = _session.Services.Accounts.All.Count == 0
            ? "还没有档案：在上面输入玩家名，点「添加」。"
            : $"共 {_session.Services.Accounts.All.Count} 个档案。";

        UpdateCurrent();
    }

    private void UpdateCurrent()
    {
        var current = _session.Services.Accounts.Current;
        if (current is null)
        {
            CurrentName.Text = "没有选中档案";
            CurrentMeta.Text = "启动时会退回到离线名 Player。";
        }
        else
        {
            CurrentName.Text = current.Name;
            CurrentMeta.Text = current.Kind switch
            {
                AccountKind.Offline => "离线档案 · 单机 / 离线服可用",
                AccountKind.ThirdParty => "第三方（LittleSkin）",
                _ => "微软账户",
            };
        }

        CurrentButton.IsEnabled = _selected is not null
                                  && !string.Equals(_selected.Name, current?.Name, StringComparison.Ordinal);
        DeleteButton.IsEnabled = _selected is not null;
    }

    private void OnAccountSelected(object? sender, SelectionChangedEventArgs e)
    {
        _selected = (AccountList.SelectedItem as ListBoxItem)?.Tag as Account;
        CurrentName.Text = _selected?.Name ?? "没有选中档案";
        CurrentMeta.Text = _selected is null
            ? "启动时会退回到离线名 Player。"
            : _selected.Kind == AccountKind.Offline ? "离线档案 · 单机 / 离线服可用" : "第三方账户";
        UpdateCurrent();
    }

    private void OnBackClick(object? sender, RoutedEventArgs e) => _back();

    private void OnAddClick(object? sender, RoutedEventArgs e)
    {
        var name = (NameBox.Text ?? string.Empty).Trim();
        if (name.Length is 0 or > 16)
        {
            Hint.Text = "玩家名要 1-16 个字符。";
            return;
        }

        try
        {
            _session.Services.Accounts.AddOffline(name);
            NameBox.Text = string.Empty;
            _setStatus($"已添加离线档案「{name}」。");
            Fill();
        }
        catch (Exception ex)
        {
            Hint.Text = "添加失败：" + ex.Message;
        }
    }

    private async void OnLoginClick(object? sender, RoutedEventArgs e)
    {
        var server = (ServerBox.Text ?? string.Empty).Trim();
        if (server.Length == 0)
        {
            server = "https://littleskin.cn/api/yggdrasil";
            ServerBox.Text = server;
        }

        var user = (UserBox.Text ?? string.Empty).Trim();
        var password = PasswordBox.Text ?? string.Empty;
        if (user.Length == 0 || password.Length == 0)
        {
            LoginHint.Text = "用户名和密码都要填。";
            LoginHint.IsVisible = true;
            return;
        }

        if (_session.Services.Accounts is not RealAccountService accounts)
        {
            LoginHint.Text = "这一版还不支持把第三方角色写进账户表。";
            LoginHint.IsVisible = true;
            return;
        }

        LoginButton.IsEnabled = false;
        LoginHint.Text = "正在登录…";
        LoginHint.IsVisible = true;

        try
        {
            var service = new CustomYggdrasilService();
            var result = await service.AuthenticateWithPasswordAsync(server, user, password);
            if (!result.Ok)
            {
                LoginHint.Text = "登录失败：" + result.Error;
                return;
            }

            if (result.AvailableProfiles.Count == 0)
            {
                LoginHint.Text = "登录成功，但这个账号下没有 Minecraft 角色。请先去 LittleSkin 网站创建角色。";
                return;
            }

            var chosen = result.SelectedProfile ?? result.AvailableProfiles[0];
            var profiles = result.AvailableProfiles
                .Select(p => new MinecraftProfile(p.Id, p.Name))
                .ToList();

            var account = accounts.AddThirdParty(
                chosen.Name, chosen.Uuid, result.AccessToken, string.Empty, server,
                result.ClientToken, tokenExpiresAt: null, profiles: profiles);
            accounts.Select(account);
            PasswordBox.Text = string.Empty;
            _setStatus($"已登录第三方档案：{account.Name}");
            LoginHint.Text = result.AvailableProfiles.Count > 1
                ? $"已用角色「{account.Name}」登录（这个账号还有 {result.AvailableProfiles.Count - 1} 个角色，换角色请重新登录）。"
                : $"已用角色「{account.Name}」登录。";
            Fill();

            try
            {
                await SkinAvatarService.TryFetchAndSaveAsync(
                    account, AppSettings.ResolveConfigDir(AppContext.BaseDirectory));
            }
            catch (Exception)
            {
            }
        }
        catch (Exception ex)
        {
            LoginHint.Text = "登录失败：" + ex.Message;
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }
    private void OnSelectClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        _session.Services.Accounts.Select(_selected);
        _setStatus($"当前档案：{_selected.Name}");
        Fill();
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        var name = _selected.Name;
        _session.Services.Accounts.Remove(name);
        _selected = null;
        _setStatus($"已删除档案「{name}」。");
        Fill();
    }
}
