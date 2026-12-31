using FloorZero.Host.App.Contracts;

namespace FloorZero.Host.App;

public static class AppContract
{
    public static readonly SectionShape<HostView> Host = new("host");
    public static readonly SectionShape<PersonView> People = new("people");
    public static readonly SectionShape<ChatView> Chats = new("chats");
    public static readonly SectionShape<OrderView> Orders = new("orders");
    public static readonly SectionShape<QuestionView> Questions = new("questions");
    public static readonly SectionShape<ApprovalView> Approvals = new("approvals");
    public static readonly SectionShape<PlanView> Plans = new("plans");
    public static readonly SectionShape<ProjectView> Projects = new("projects");
    public static readonly SectionShape<AccountView> Accounts = new("accounts");
    public static readonly SectionShape<AlarmView> Alarm = new("alarm");
    public static readonly SectionShape<FigureView> Figures = new("figures");
    public static readonly SectionShape<OfficeSettings> Office = new("office");

    public static readonly FlowShape<LogLine> Log = new("log");
    public static readonly FlowShape<ChatEntry> Chat = new("chat");
    public static readonly FlowShape<MomentView> Moments = new("moments");

    public static readonly CallShape<LogPageRequest, LogPage> LogPage = new("log.page");
    public static readonly CallShape<LogEntryRequest, LogEntryView> LogEntry = new("log.entry");

    public static readonly CallShape<ChatPageRequest, ChatPage> ChatPage = new("chat.page");
    public static readonly CallShape<SayRequest, SayAnswer> ChatSay = new("chat.say");
    public static readonly CallShape<ReadChatRequest, Done> ChatRead = new("chat.read");

    public static readonly CallShape<AnswerQuestionRequest, Done> QuestionsAnswer = new("questions.answer");

    public static readonly CallShape<DecideApprovalRequest, Done> ApprovalsDecide = new("approvals.decide");
    public static readonly CallShape<Empty, StandingList> ApprovalsStanding = new("approvals.standing");
    public static readonly CallShape<RevokeApprovalRequest, Done> ApprovalsRevoke = new("approvals.revoke");

    public static readonly CallShape<CheckOrderRequest, Done> OrdersCheck = new("orders.check");
    public static readonly CallShape<CancelOrderRequest, Done> OrdersCancel = new("orders.cancel");
    public static readonly CallShape<UrgentOrderRequest, Done> OrdersUrgent = new("orders.urgent");

    public static readonly CallShape<Empty, Done> AlarmRaise = new("alarm.raise");
    public static readonly CallShape<Empty, Done> AlarmRelease = new("alarm.release");

    public static readonly CallShape<GetPlanRequest, PlanDetail> PlansGet = new("plans.get");
    public static readonly CallShape<CommentPlanRequest, Done> PlansComment = new("plans.comment");
    public static readonly CallShape<DecidePlanRequest, Done> PlansDecide = new("plans.decide");

    public static readonly CallShape<GetProjectRequest, ProjectDetail> ProjectsGet = new("projects.get");
    public static readonly CallShape<SaveProjectRequest, SaveAnswer> ProjectsSave = new("projects.save");
    public static readonly CallShape<PauseProjectRequest, Done> ProjectsPause = new("projects.pause");

    public static readonly CallShape<OpenPreviewRequest, PreviewLink> PreviewsOpen = new("previews.open");

    public static readonly CallShape<SearchMemoryRequest, MemoryList> MemorySearch = new("memory.search");
    public static readonly CallShape<SaveMemoryRequest, Done> MemorySave = new("memory.save");
    public static readonly CallShape<DeleteMemoryRequest, Done> MemoryDelete = new("memory.delete");

    public static readonly CallShape<Empty, UsageOverview> UsageOverview = new("usage.overview");

    public static readonly CallShape<Empty, SettingsView> SettingsGet = new("settings.get");
    public static readonly CallShape<SettingsDraft, SaveAnswer> SettingsSave = new("settings.save");
    public static readonly CallShape<ConnectionDraft, ConnectAnswer> SettingsConnect = new("settings.connect");
    public static readonly CallShape<ConnectionDraft, ConnectAnswer> SettingsPrepare = new("settings.prepare");
    public static readonly CallShape<Empty, Done> SettingsApply = new("settings.apply");
    public static readonly CallShape<SetMotionRequest, Done> SettingsMotion = new("settings.motion");

    public static readonly CallShape<SaveAccountRequest, SaveAnswer> AccountsSave = new("accounts.save");
    public static readonly CallShape<SetApiKeyRequest, Done> ApiKeySet = new("apiKey.set");
    public static readonly CallShape<Empty, Done> ApiKeyRemove = new("apiKey.remove");

    public static readonly CallShape<Empty, ToolsView> ProfileSync = new("profile.sync");

    public static readonly CallShape<SaveFigureRequest, Done> FiguresSave = new("figures.save");
    public static readonly CallShape<SaveOfficeRequest, Done> OfficeSave = new("office.save");
}
