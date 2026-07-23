using RBX_Alt_Manager.Classes;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RBX_Alt_Manager.Forms
{
    public sealed class LocalAccountControl : UserControl
    {
        [DllImport("user32.dll")]
        private static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);

        private const int SW_MINIMIZE = 6;

        private readonly ComboBox SourceAccount = new ComboBox();
        private readonly CheckedListBox TargetAccounts = new CheckedListBox();
        private readonly Button RefreshButton = new Button();
        private readonly Button JoinButton = new Button();
        private readonly CheckBox PersistenceFollow = new CheckBox();
        private readonly Label ServerStatus = new Label();
        private readonly Label ProcessStatus = new Label();
        private readonly CheckBox AutoMinimize = new CheckBox();
        private readonly CheckBox AutoCloseExcess = new CheckBox();
        private readonly NumericUpDown MaximumInstances = new NumericUpDown();
        private readonly CheckBox AutoRelaunch = new CheckBox();
        private readonly TextBox RelaunchPlaceId = new TextBox();
        private readonly TextBox RelaunchJobId = new TextBox();
        private readonly NumericUpDown RelaunchDelay = new NumericUpDown();
        private readonly Label AutomationStatus = new Label();
        private readonly Timer ProcessTimer = new Timer();
        private readonly Timer RelaunchTimer = new Timer();
        private readonly Timer PersistenceTimer = new Timer();
        private static readonly Regex LocalJoinRegex = new Regex("! Joining game '([0-9a-fA-F-]{36})' place ([0-9]+)", RegexOptions.Compiled);
        private static readonly Regex LocalUserRegex = new Regex(@"userid:(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private readonly Dictionary<long, DateTime> LastRelaunch = new Dictionary<long, DateTime>();

        private bool refreshing;
        private bool joining;
        private bool automationBusy;
        private bool persistenceBusy;
        private long persistenceQueenUserId;
        private long persistencePlaceId;
        private string persistenceJobId;

        private sealed class AccountItem
        {
            public Account Account { get; set; }
            public UserPresence Presence { get; set; }

            public override string ToString()
            {
                return string.IsNullOrWhiteSpace(Account.Alias)
                    ? Account.Username
                    : $"{Account.Alias} ({Account.Username})";
            }
        }

        public LocalAccountControl()
        {
            Dock = DockStyle.Fill;
            Padding = new Padding(12);
            BuildInterface();
            LoadSettings();

            ProcessTimer.Interval = 2000;
            ProcessTimer.Tick += ProcessTimer_Tick;
            ProcessTimer.Start();

            RelaunchTimer.Interval = 10000;
            RelaunchTimer.Tick += RelaunchTimer_Tick;
            RelaunchTimer.Start();

            PersistenceTimer.Interval = 5000;
            PersistenceTimer.Tick += PersistenceTimer_Tick;
            PersistenceTimer.Start();

            _ = RefreshPresenceAsync();
        }

        public void ApplyTheme()
        {
            ApplyLocalTheme(Controls);
            Invalidate(true);
        }

        private static void ApplyLocalTheme(Control.ControlCollection controls)
        {
            foreach (Control control in controls)
            {
                if (control is Button button)
                {
                    button.BackColor = ThemeEditor.ButtonsBackground;
                    button.ForeColor = ThemeEditor.ButtonsForeground;
                    button.FlatStyle = ThemeEditor.ButtonStyle;
                    button.FlatAppearance.BorderColor = ThemeEditor.ButtonsBorder;
                }
                else if (control is TextBox || control is RichTextBox || control is ComboBox || control is NumericUpDown || control is CheckedListBox)
                {
                    control.BackColor = ThemeEditor.TextBoxesBackground;
                    control.ForeColor = ThemeEditor.TextBoxesForeground;
                }
                else
                {
                    control.BackColor = ThemeEditor.FormsBackground;
                    control.ForeColor = ThemeEditor.FormsForeground;
                }

                if (control.HasChildren)
                    ApplyLocalTheme(control.Controls);
            }
        }

        private void BuildInterface()
        {
            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(16, 5) };
            tabs.TabPages.Add(BuildServerSyncPage());
            tabs.TabPages.Add(BuildProcessPage());
            tabs.TabPages.Add(BuildAutomationPage());
            Controls.Add(tabs);
        }

        private TabPage BuildServerSyncPage()
        {
            var page = new TabPage("Server Sync") { Padding = new Padding(12) };
            var layout = new TableLayoutPanel
            {
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                RowCount = 6
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var heading = new Label
            {
                AutoSize = true,
                Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
                Text = "Same Server Joining"
            };
            layout.Controls.Add(heading, 0, 0);
            layout.SetColumnSpan(heading, 2);

            layout.Controls.Add(new Label
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Text = "Running source account"
            }, 0, 1);

            var sourceFlow = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };
            SourceAccount.DropDownStyle = ComboBoxStyle.DropDownList;
            SourceAccount.Width = 300;
            SourceAccount.SelectedIndexChanged += SourceAccount_SelectedIndexChanged;
            RefreshButton.AutoSize = true;
            RefreshButton.Text = "Refresh";
            RefreshButton.Click += async (sender, args) => await RefreshPresenceAsync();
            sourceFlow.Controls.Add(SourceAccount);
            sourceFlow.Controls.Add(RefreshButton);
            layout.Controls.Add(sourceFlow, 1, 1);

            var targetGroup = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Accounts to join (all others are selected by default)"
            };
            TargetAccounts.CheckOnClick = true;
            TargetAccounts.Dock = DockStyle.Fill;
            targetGroup.Controls.Add(TargetAccounts);
            layout.Controls.Add(targetGroup, 0, 2);
            layout.SetColumnSpan(targetGroup, 2);

            PersistenceFollow.AutoSize = true;
            PersistenceFollow.Text = "Persistence Follow: checked worker bees follow the selected queen when her server changes";
            PersistenceFollow.CheckedChanged += PersistenceFollow_CheckedChanged;
            layout.Controls.Add(PersistenceFollow, 0, 3);
            layout.SetColumnSpan(PersistenceFollow, 2);

            JoinButton.Anchor = AnchorStyles.Right;
            JoinButton.AutoSize = true;
            JoinButton.Enabled = false;
            JoinButton.Padding = new Padding(14, 4, 14, 4);
            JoinButton.Text = "Join Selected Accounts to Source Server";
            JoinButton.Click += JoinButton_Click;
            layout.Controls.Add(JoinButton, 1, 4);

            ServerStatus.AutoEllipsis = true;
            ServerStatus.AutoSize = true;
            ServerStatus.Text = "Checking managed account presence...";
            layout.Controls.Add(ServerStatus, 0, 5);
            layout.SetColumnSpan(ServerStatus, 2);

            page.Controls.Add(layout);
            return page;
        }

        private TabPage BuildProcessPage()
        {
            var page = new TabPage("Process Controls") { Padding = new Padding(12) };
            var flow = new FlowLayoutPanel
            {
                AutoScroll = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                Padding = new Padding(4),
                WrapContents = false
            };

            var heading = new Label
            {
                AutoSize = true,
                Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
                Text = "Local Roblox Instances"
            };
            ProcessStatus.AutoSize = true;
            ProcessStatus.Margin = new Padding(3, 8, 3, 12);

            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            var minimizeAll = new Button { AutoSize = true, Padding = new Padding(12, 4, 12, 4), Text = "Minimize All" };
            minimizeAll.Click += (sender, args) => MinimizeAllRoblox();
            var closeAll = new Button { AutoSize = true, Padding = new Padding(12, 4, 12, 4), Text = "Close All" };
            closeAll.Click += CloseAll_Click;
            buttons.Controls.Add(minimizeAll);
            buttons.Controls.Add(closeAll);

            AutoMinimize.AutoSize = true;
            AutoMinimize.Text = "Automatically minimize Roblox windows";
            AutoMinimize.CheckedChanged += (sender, args) => SaveControlSettings();

            var maxFlow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
            maxFlow.Controls.Add(new Label { Anchor = AnchorStyles.Left, AutoSize = true, Text = "Maximum instances (0 = unlimited)" });
            MaximumInstances.Maximum = 100;
            MaximumInstances.Width = 70;
            MaximumInstances.ValueChanged += (sender, args) => SaveControlSettings();
            maxFlow.Controls.Add(MaximumInstances);

            AutoCloseExcess.AutoSize = true;
            AutoCloseExcess.Text = "Close newest instances when the limit is exceeded";
            AutoCloseExcess.CheckedChanged += (sender, args) => SaveControlSettings();

            flow.Controls.Add(heading);
            flow.Controls.Add(ProcessStatus);
            flow.Controls.Add(buttons);
            flow.Controls.Add(AutoMinimize);
            flow.Controls.Add(maxFlow);
            flow.Controls.Add(AutoCloseExcess);
            page.Controls.Add(flow);
            return page;
        }

        private TabPage BuildAutomationPage()
        {
            var page = new TabPage("Automation") { Padding = new Padding(12) };
            var layout = new TableLayoutPanel
            {
                AutoScroll = true,
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                RowCount = 6
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            var heading = new Label
            {
                AutoSize = true,
                Font = new Font(Font.FontFamily, 14, FontStyle.Bold),
                Text = "Auto Relaunch"
            };
            layout.Controls.Add(heading, 0, 0);
            layout.SetColumnSpan(heading, 2);

            AutoRelaunch.AutoSize = true;
            AutoRelaunch.Text = "Relaunch checked Server Sync accounts when they leave the game";
            AutoRelaunch.CheckedChanged += (sender, args) => SaveControlSettings();
            layout.Controls.Add(AutoRelaunch, 0, 1);
            layout.SetColumnSpan(AutoRelaunch, 2);

            layout.Controls.Add(new Label { Anchor = AnchorStyles.Left, AutoSize = true, Text = "Place ID" }, 0, 2);
            RelaunchPlaceId.Dock = DockStyle.Top;
            RelaunchPlaceId.TextChanged += (sender, args) => SaveControlSettings();
            layout.Controls.Add(RelaunchPlaceId, 1, 2);

            layout.Controls.Add(new Label { Anchor = AnchorStyles.Left, AutoSize = true, Text = "Job ID (optional)" }, 0, 3);
            RelaunchJobId.Dock = DockStyle.Top;
            RelaunchJobId.TextChanged += (sender, args) => SaveControlSettings();
            layout.Controls.Add(RelaunchJobId, 1, 3);

            layout.Controls.Add(new Label { Anchor = AnchorStyles.Left, AutoSize = true, Text = "Relaunch cooldown (seconds)" }, 0, 4);
            RelaunchDelay.Minimum = 10;
            RelaunchDelay.Maximum = 3600;
            RelaunchDelay.ValueChanged += (sender, args) => SaveControlSettings();
            layout.Controls.Add(RelaunchDelay, 1, 4);

            AutomationStatus.AutoSize = true;
            AutomationStatus.Text = "Automation is off.";
            layout.Controls.Add(AutomationStatus, 0, 5);
            layout.SetColumnSpan(AutomationStatus, 2);

            page.Controls.Add(layout);
            return page;
        }

        private void LoadSettings()
        {
            EnsureSetting("AutoMinimize", "false");
            EnsureSetting("AutoCloseExcess", "false");
            EnsureSetting("MaximumInstances", "0");
            EnsureSetting("AutoRelaunch", "false");
            EnsureSetting("RelaunchPlaceId", "");
            EnsureSetting("RelaunchJobId", "");
            EnsureSetting("RelaunchDelay", "60");
            EnsureSetting("PersistenceFollow", "false");

            AutoMinimize.Checked = AccountManager.AccountControl.Get<bool>("AutoMinimize");
            AutoCloseExcess.Checked = AccountManager.AccountControl.Get<bool>("AutoCloseExcess");
            MaximumInstances.Value = Math.Max(MaximumInstances.Minimum, Math.Min(MaximumInstances.Maximum, AccountManager.AccountControl.Get<decimal>("MaximumInstances")));
            AutoRelaunch.Checked = AccountManager.AccountControl.Get<bool>("AutoRelaunch");
            RelaunchPlaceId.Text = AccountManager.AccountControl.Get("RelaunchPlaceId");
            RelaunchJobId.Text = AccountManager.AccountControl.Get("RelaunchJobId");
            RelaunchDelay.Value = Math.Max(RelaunchDelay.Minimum, Math.Min(RelaunchDelay.Maximum, AccountManager.AccountControl.Get<decimal>("RelaunchDelay")));
            PersistenceFollow.Checked = AccountManager.AccountControl.Get<bool>("PersistenceFollow");
        }

        private static void EnsureSetting(string name, string value)
        {
            if (!AccountManager.AccountControl.Exists(name))
                AccountManager.AccountControl.Set(name, value);
        }

        private void SaveControlSettings()
        {
            if (AccountManager.IniSettings == null)
                return;

            AccountManager.AccountControl.Set("AutoMinimize", AutoMinimize.Checked ? "true" : "false");
            AccountManager.AccountControl.Set("AutoCloseExcess", AutoCloseExcess.Checked ? "true" : "false");
            AccountManager.AccountControl.Set("MaximumInstances", MaximumInstances.Value.ToString());
            AccountManager.AccountControl.Set("AutoRelaunch", AutoRelaunch.Checked ? "true" : "false");
            AccountManager.AccountControl.Set("RelaunchPlaceId", RelaunchPlaceId.Text.Trim());
            AccountManager.AccountControl.Set("RelaunchJobId", RelaunchJobId.Text.Trim());
            AccountManager.AccountControl.Set("RelaunchDelay", RelaunchDelay.Value.ToString());
            AccountManager.AccountControl.Set("PersistenceFollow", PersistenceFollow.Checked ? "true" : "false");
            AccountManager.IniSettings.Save("RAMSettings.ini");
        }

        private async Task RefreshPresenceAsync()
        {
            if (refreshing)
                return;

            refreshing = true;
            RefreshButton.Enabled = false;
            JoinButton.Enabled = false;
            ServerStatus.Text = "Checking Roblox presence...";
            long previousSource = (SourceAccount.SelectedItem as AccountItem)?.Account.UserID ?? 0;

            try
            {
                List<Account> accounts = AccountManager.AccountsList
                    .Where(account => account != null && account.UserID > 0)
                    .ToList();
                var presenceByUser = new Dictionary<long, UserPresence>();

                for (int index = 0; index < accounts.Count; index += 50)
                {
                    long[] userIds = accounts.Skip(index).Take(50).Select(account => account.UserID).ToArray();
                    Dictionary<long, UserPresence> batch = await Presence.GetPresence(userIds);
                    if (batch == null)
                        throw new Exception("Roblox Presence did not return a response.");

                    foreach (KeyValuePair<long, UserPresence> entry in batch)
                        presenceByUser[entry.Key] = entry.Value;
                }

                // Roblox Presence can lag behind teleports. The running client's newest
                // join log is the authoritative local source for its current place/job.
                Dictionary<long, UserPresence> localPresence = await Task.Run(() =>
                    GetLocalServerPresence(accounts.Select(account => account.UserID)));
                foreach (KeyValuePair<long, UserPresence> entry in localPresence)
                    presenceByUser[entry.Key] = entry.Value;

                // Public presence can report privacy-hidden accounts as offline and omit
                // place/job IDs. Query each affected account as itself before filtering it out.
                foreach (Account account in accounts)
                {
                    presenceByUser.TryGetValue(account.UserID, out UserPresence visiblePresence);
                    if (IsJoinable(new AccountItem { Account = account, Presence = visiblePresence }))
                        continue;

                    ServerStatus.Text = $"Checking {account.Username}'s private presence...";
                    UserPresence authenticatedPresence = await Presence.GetPresenceForAccount(account);
                    if (authenticatedPresence != null)
                        presenceByUser[account.UserID] = authenticatedPresence;
                }

                var items = accounts.Select(account => new AccountItem
                {
                    Account = account,
                    Presence = presenceByUser.TryGetValue(account.UserID, out UserPresence presence) ? presence : null
                }).ToList();
                var sources = items.Where(IsJoinable).OrderBy(item => item.Account.Username).ToList();

                SourceAccount.BeginUpdate();
                SourceAccount.Items.Clear();
                SourceAccount.Items.AddRange(sources.Cast<object>().ToArray());
                SourceAccount.EndUpdate();

                TargetAccounts.BeginUpdate();
                TargetAccounts.Items.Clear();
                foreach (AccountItem item in items.OrderBy(item => item.Account.Username))
                    TargetAccounts.Items.Add(item, true);
                TargetAccounts.EndUpdate();

                if (sources.Count == 0)
                {
                    ServerStatus.Text = "No managed accounts are currently in a joinable server.";
                    return;
                }

                SourceAccount.SelectedItem = sources.FirstOrDefault(item => item.Account.UserID == previousSource) ?? sources[0];
                JoinButton.Enabled = TargetAccounts.CheckedItems.Count > 0;
                ServerStatus.Text = $"Found {sources.Count} live source account{(sources.Count == 1 ? string.Empty : "s")}.";
            }
            catch (Exception exception)
            {
                ServerStatus.Text = $"Presence check failed: {exception.Message}";
                Program.Logger.Error($"Server Sync presence refresh failed: {exception}");
            }
            finally
            {
                refreshing = false;
                RefreshButton.Enabled = true;
            }
        }

        private static bool IsJoinable(AccountItem item)
        {
            return item.Presence != null
                && item.Presence.userPresenceType == UserPresenceType.InGame
                && item.Presence.placeId.HasValue
                && item.Presence.placeId.Value > 0
                && !string.IsNullOrWhiteSpace(item.Presence.gameId);
        }

        private void SourceAccount_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!(SourceAccount.SelectedItem is AccountItem source))
                return;

            if (persistenceQueenUserId != source.Account.UserID)
            {
                persistenceQueenUserId = source.Account.UserID;
                persistencePlaceId = 0;
                persistenceJobId = null;

                if (PersistenceFollow.Checked)
                    ServerStatus.Text = $"Persistence Follow is arming {source.Account.Username} as queen...";
            }

            for (int index = 0; index < TargetAccounts.Items.Count; index++)
            {
                var item = (AccountItem)TargetAccounts.Items[index];
                TargetAccounts.SetItemChecked(index, item.Account.UserID != source.Account.UserID);
            }

            JoinButton.Enabled = TargetAccounts.CheckedItems.Count > 0;
        }

        private void PersistenceFollow_CheckedChanged(object sender, EventArgs e)
        {
            persistenceQueenUserId = (SourceAccount.SelectedItem as AccountItem)?.Account.UserID ?? 0;
            persistencePlaceId = 0;
            persistenceJobId = null;
            SaveControlSettings();

            if (PersistenceFollow.Checked)
                ServerStatus.Text = persistenceQueenUserId > 0
                    ? "Persistence Follow is arming the selected queen; no workers will launch until her server changes."
                    : "Persistence Follow is on. Refresh and select a live queen account.";
            else
                ServerStatus.Text = "Persistence Follow is off.";
        }

        private async void JoinButton_Click(object sender, EventArgs e)
        {
            if (joining || !(SourceAccount.SelectedItem is AccountItem source))
                return;

            joining = true;
            JoinButton.Enabled = false;
            RefreshButton.Enabled = false;

            try
            {
                if (!AccountManager.General.Get<bool>("EnableMultiRbx") || !AccountManager.Instance.UpdateMultiRoblox())
                {
                    ServerStatus.Text = "Multi Roblox is not active. Close Roblox, restart Account Manager first, then try again.";
                    MessageBox.Show(
                        "Server Sync stopped before launching anything because Account Manager does not own Roblox's multi-instance lock.\n\nClose every Roblox window, restart Account Manager first, and then launch the source account.",
                        "Server Sync",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                ServerStatus.Text = $"Refreshing {source.Account.Username}'s server...";
                Dictionary<long, UserPresence> localPresence = await Task.Run(() =>
                    GetLocalServerPresence(new[] { source.Account.UserID }));
                localPresence.TryGetValue(source.Account.UserID, out UserPresence current);
                current = current
                    ?? await Presence.GetPresenceForAccount(source.Account)
                    ?? await Presence.GetPresenceSingular(source.Account.UserID);
                var currentItem = new AccountItem { Account = source.Account, Presence = current };
                if (!IsJoinable(currentItem))
                {
                    ServerStatus.Text = "The source account is no longer in a joinable server.";
                    return;
                }

                List<Account> targets = TargetAccounts.CheckedItems.Cast<AccountItem>()
                    .Select(item => item.Account)
                    .Where(account => account.UserID != source.Account.UserID)
                    .ToList();
                DispatchResult dispatch = await DispatchTargetsAsync(targets, current.placeId.Value, current.gameId);

                ServerStatus.Text = $"Dispatched {dispatch.Launched}/{targets.Count} account{(targets.Count == 1 ? string.Empty : "s")} to the source server.";
                if (dispatch.Failures.Count > 0)
                    MessageBox.Show(string.Join("\n\n", dispatch.Failures), "Server Sync", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception exception)
            {
                ServerStatus.Text = $"Server Sync failed: {exception.Message}";
                Program.Logger.Error($"Server Sync failed: {exception}");
            }
            finally
            {
                joining = false;
                RefreshButton.Enabled = true;
                JoinButton.Enabled = SourceAccount.Items.Count > 0;
            }
        }

        private sealed class DispatchResult
        {
            public int Launched { get; set; }
            public List<string> Failures { get; set; }
        }

        private async Task<DispatchResult> DispatchTargetsAsync(List<Account> targets, long placeId, string jobId)
        {
            int launched = 0;
            int completed = 0;
            var failures = new ConcurrentBag<string>();
            const int launchStaggerMilliseconds = 500;

            Task[] launches = targets.Select((target, index) => Task.Run(async () =>
            {
                // A tiny stagger prevents Windows' roblox-player URI handler from
                // dropping a burst while still launching every account in parallel.
                if (index > 0)
                    await Task.Delay(index * launchStaggerMilliseconds);

                SetServerStatus($"Dispatching {target.Username} ({index + 1}/{targets.Count})...");
                string result = await target.JoinServer(placeId, jobId, Internal: true);
                if (result.Contains("Success"))
                    System.Threading.Interlocked.Increment(ref launched);
                else
                    failures.Add($"{target.Username}: {result}");

                int finished = System.Threading.Interlocked.Increment(ref completed);
                SetServerStatus($"Dispatched {finished}/{targets.Count} account{(targets.Count == 1 ? string.Empty : "s")}...");
            })).ToArray();

            await Task.WhenAll(launches);
            return new DispatchResult { Launched = launched, Failures = failures.ToList() };
        }

        private void SetServerStatus(string text)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(SetServerStatus), text);
                return;
            }

            ServerStatus.Text = text;
        }

        private static Dictionary<long, UserPresence> GetLocalServerPresence(IEnumerable<long> managedUserIds)
        {
            var wanted = new HashSet<long>(managedUserIds.Where(userId => userId > 0));
            var results = new Dictionary<long, UserPresence>();
            string logFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs");
            if (wanted.Count == 0 || !Directory.Exists(logFolder))
                return results;

            FileInfo[] logs = new DirectoryInfo(logFolder)
                .GetFiles("*_Player_*_last.log")
                .OrderByDescending(file => file.LastWriteTimeUtc)
                .Take(64)
                .ToArray();

            foreach (FileInfo log in logs)
            {
                if (wanted.All(results.ContainsKey))
                    break;

                var foundInFile = new Dictionary<long, UserPresence>();
                long pendingPlaceId = 0;
                string pendingJobId = null;

                try
                {
                    using (var stream = new FileStream(log.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            Match join = LocalJoinRegex.Match(line);
                            if (join.Success)
                            {
                                pendingJobId = join.Groups[1].Value;
                                long.TryParse(join.Groups[2].Value, out pendingPlaceId);
                                continue;
                            }

                            if (pendingPlaceId <= 0 || string.IsNullOrWhiteSpace(pendingJobId))
                                continue;

                            Match user = LocalUserRegex.Match(line);
                            if (user.Success && long.TryParse(user.Groups[1].Value, out long userId) && wanted.Contains(userId))
                            {
                                foundInFile[userId] = new UserPresence
                                {
                                    userId = userId,
                                    userPresenceType = UserPresenceType.InGame,
                                    placeId = pendingPlaceId,
                                    rootPlaceId = pendingPlaceId,
                                    gameId = pendingJobId,
                                    lastLocation = "Local Roblox client"
                                };
                            }
                        }
                    }

                    foreach (KeyValuePair<long, UserPresence> entry in foundInFile)
                        if (!results.ContainsKey(entry.Key))
                            results[entry.Key] = entry.Value;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }

            return results;
        }

        private async void PersistenceTimer_Tick(object sender, EventArgs e)
        {
            if (!PersistenceFollow.Checked || persistenceBusy || joining || refreshing)
                return;

            if (!(SourceAccount.SelectedItem is AccountItem source))
            {
                ServerStatus.Text = "Persistence Follow is waiting for a live queen account.";
                return;
            }

            if (persistenceQueenUserId != source.Account.UserID)
            {
                persistenceQueenUserId = source.Account.UserID;
                persistencePlaceId = 0;
                persistenceJobId = null;
            }

            persistenceBusy = true;
            bool ownsJoiningState = false;
            try
            {
                Dictionary<long, UserPresence> localPresence = await Task.Run(() =>
                    GetLocalServerPresence(new[] { source.Account.UserID }));
                localPresence.TryGetValue(source.Account.UserID, out UserPresence current);
                current = current
                    ?? await Presence.GetPresenceForAccount(source.Account)
                    ?? await Presence.GetPresenceSingular(source.Account.UserID);

                if (!IsJoinable(new AccountItem { Account = source.Account, Presence = current }))
                {
                    ServerStatus.Text = $"Persistence Follow is waiting for {source.Account.Username} to enter a joinable server.";
                    return;
                }

                if (persistencePlaceId <= 0 || string.IsNullOrWhiteSpace(persistenceJobId))
                {
                    persistencePlaceId = current.placeId.Value;
                    persistenceJobId = current.gameId;
                    ServerStatus.Text = $"Persistence Follow armed: {source.Account.Username} is queen; watching place {persistencePlaceId}, job {persistenceJobId}.";
                    Program.Logger.Info($"Persistence Follow armed for {source.Account.Username}: place {persistencePlaceId}, job {persistenceJobId}");
                    return;
                }

                bool serverChanged = persistencePlaceId != current.placeId.Value
                    || !string.Equals(persistenceJobId, current.gameId, StringComparison.OrdinalIgnoreCase);
                if (!serverChanged || joining)
                    return;

                List<Account> targets = TargetAccounts.CheckedItems.Cast<AccountItem>()
                    .Select(item => item.Account)
                    .Where(account => account.UserID != source.Account.UserID)
                    .ToList();
                if (targets.Count == 0)
                {
                    ServerStatus.Text = "Persistence Follow detected a queen server change, but no worker bees are checked.";
                    persistencePlaceId = current.placeId.Value;
                    persistenceJobId = current.gameId;
                    return;
                }

                if (!AccountManager.General.Get<bool>("EnableMultiRbx") || !AccountManager.Instance.UpdateMultiRoblox())
                {
                    ServerStatus.Text = "Persistence Follow detected a change but Multi Roblox is not active; waiting to retry.";
                    return;
                }

                long oldPlaceId = persistencePlaceId;
                string oldJobId = persistenceJobId;
                persistencePlaceId = current.placeId.Value;
                persistenceJobId = current.gameId;
                joining = true;
                ownsJoiningState = true;
                JoinButton.Enabled = false;
                RefreshButton.Enabled = false;

                Program.Logger.Info($"Persistence Follow detected {source.Account.Username} moving from place {oldPlaceId}, job {oldJobId} to place {persistencePlaceId}, job {persistenceJobId}; dispatching {targets.Count} worker(s)");
                ServerStatus.Text = $"Queen moved; sending {targets.Count} worker bee{(targets.Count == 1 ? string.Empty : "s")} to the new server...";
                DispatchResult dispatch = await DispatchTargetsAsync(targets, persistencePlaceId, persistenceJobId);
                ServerStatus.Text = $"Persistence Follow sent {dispatch.Launched}/{targets.Count} worker bee{(targets.Count == 1 ? string.Empty : "s")} to the queen's new server.";

                if (dispatch.Failures.Count > 0)
                    Program.Logger.Warn($"Persistence Follow dispatch failures: {string.Join(" | ", dispatch.Failures)}");
            }
            catch (Exception exception)
            {
                ServerStatus.Text = $"Persistence Follow check failed: {exception.Message}";
                Program.Logger.Error($"Persistence Follow failed: {exception}");
            }
            finally
            {
                persistenceBusy = false;
                if (ownsJoiningState)
                {
                    joining = false;
                    RefreshButton.Enabled = true;
                    JoinButton.Enabled = SourceAccount.Items.Count > 0 && TargetAccounts.CheckedItems.Count > 0;
                }
            }
        }

        private void ProcessTimer_Tick(object sender, EventArgs e)
        {
            Process[] processes = GetRobloxProcesses();
            ProcessStatus.Text = $"{processes.Length} Roblox instance{(processes.Length == 1 ? string.Empty : "s")} detected.";

            if (AutoMinimize.Checked)
                MinimizeAllRoblox();

            int maximum = (int)MaximumInstances.Value;
            if (AutoCloseExcess.Checked && maximum > 0 && processes.Length > maximum)
            {
                foreach (Process process in processes.OrderByDescending(GetStartTimeSafe).Take(processes.Length - maximum))
                    TryKill(process);
            }
        }

        private static Process[] GetRobloxProcesses()
        {
            return Process.GetProcessesByName("RobloxPlayerBeta")
                .Where(process => !process.HasExited)
                .ToArray();
        }

        private static DateTime GetStartTimeSafe(Process process)
        {
            try { return process.StartTime; }
            catch { return DateTime.MinValue; }
        }

        private static void MinimizeAllRoblox()
        {
            foreach (Process process in GetRobloxProcesses())
                if (process.MainWindowHandle != IntPtr.Zero)
                    ShowWindowAsync(process.MainWindowHandle, SW_MINIMIZE);
        }

        private void CloseAll_Click(object sender, EventArgs e)
        {
            Process[] processes = GetRobloxProcesses();
            if (processes.Length == 0)
                return;

            if (MessageBox.Show($"Close all {processes.Length} Roblox instances?", "Roblox Account Manager", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            foreach (Process process in processes)
                TryKill(process);
        }

        private static void TryKill(Process process)
        {
            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (Exception exception)
            {
                Program.Logger.Warn($"Failed to close Roblox process {process.Id}: {exception.Message}");
            }
        }

        private async void RelaunchTimer_Tick(object sender, EventArgs e)
        {
            if (!AutoRelaunch.Checked || automationBusy)
                return;

            if (!long.TryParse(RelaunchPlaceId.Text.Trim(), out long placeId) || placeId <= 0)
            {
                AutomationStatus.Text = "Enter a valid Place ID to enable auto relaunch.";
                return;
            }

            List<Account> accounts = TargetAccounts.CheckedItems.Cast<AccountItem>().Select(item => item.Account).ToList();
            if (accounts.Count == 0)
            {
                AutomationStatus.Text = "Check at least one account on the Server Sync tab.";
                return;
            }

            automationBusy = true;
            try
            {
                Dictionary<long, UserPresence> presence = await Presence.GetPresence(accounts.Select(account => account.UserID).ToArray());
                int launched = 0;

                foreach (Account account in accounts)
                {
                    UserPresence state = null;
                    presence?.TryGetValue(account.UserID, out state);
                    if (state == null || state.userPresenceType != UserPresenceType.InGame)
                        state = await Presence.GetPresenceForAccount(account) ?? state;

                    bool inGame = state != null && state.userPresenceType == UserPresenceType.InGame;
                    bool coolingDown = LastRelaunch.TryGetValue(account.UserID, out DateTime last)
                        && (DateTime.Now - last).TotalSeconds < (double)RelaunchDelay.Value;

                    if (!inGame && !coolingDown)
                    {
                        LastRelaunch[account.UserID] = DateTime.Now;
                        string result = await account.JoinServer(placeId, RelaunchJobId.Text.Trim(), Internal: true);
                        if (result.Contains("Success"))
                            launched++;
                    }
                }

                AutomationStatus.Text = launched > 0
                    ? $"Relaunched {launched} account{(launched == 1 ? string.Empty : "s")} at {DateTime.Now:T}."
                    : $"All checked accounts are in-game or cooling down. Checked at {DateTime.Now:T}.";
            }
            catch (Exception exception)
            {
                AutomationStatus.Text = $"Auto relaunch check failed: {exception.Message}";
                Program.Logger.Error($"Auto relaunch failed: {exception}");
            }
            finally
            {
                automationBusy = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ProcessTimer.Stop();
                RelaunchTimer.Stop();
                PersistenceTimer.Stop();
                ProcessTimer.Dispose();
                RelaunchTimer.Dispose();
                PersistenceTimer.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    public sealed class LocalAccountControlForm : Form
    {
        private readonly LocalAccountControl content;

        public LocalAccountControlForm()
        {
            Text = "Account Control";
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimumSize = new Size(720, 520);
            ClientSize = new Size(820, 600);
            ShowInTaskbar = false;

            content = new LocalAccountControl { Dock = DockStyle.Fill };
            Controls.Add(content);
            FormClosing += LocalAccountControlForm_FormClosing;
        }

        public void ApplyTheme()
        {
            BackColor = ThemeEditor.FormsBackground;
            ForeColor = ThemeEditor.FormsForeground;
            content.ApplyTheme();
        }

        private void LocalAccountControlForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
