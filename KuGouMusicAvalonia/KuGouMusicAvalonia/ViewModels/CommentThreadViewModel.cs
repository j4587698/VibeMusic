using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KuGou.Lite;
using KuGouMusicAvalonia.Services;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace KuGouMusicAvalonia.ViewModels;

public sealed partial class CommentThreadViewModel : ViewModelBase
{
    private const int PageSize = 30;

    private string _resourceType = string.Empty;
    private string _specialId = string.Empty;
    private string _threadId = string.Empty;
    private string _resourceName = string.Empty;
    private string? _mixSongId;
    private string _replyTargetId = "0";
    private string _replyTargetContent = string.Empty;
    private int _page;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isSending;

    [ObservableProperty]
    private string _targetUserName = string.Empty;

    [ObservableProperty]
    private string _replyTargetUserName = string.Empty;

    [ObservableProperty]
    private bool _isReplyingToNestedComment;

    [ObservableProperty]
    private string _targetCommentId = string.Empty;

    [ObservableProperty]
    private string _targetCommentText = string.Empty;

    [ObservableProperty]
    private string _draft = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _canLoadMore;

    public ObservableCollection<KugouComment> Replies { get; } = new();

    public async Task ToggleAsync(
        KugouComment comment,
        string resourceType,
        string fallbackSpecialId,
        string resourceName,
        string? mixSongId = null)
    {
        var targetId = FirstNonEmpty(comment.Id, comment.Tid);
        if (IsOpen && TargetCommentId == targetId)
        {
            IsOpen = false;
            return;
        }
        if (IsLoading || IsSending) return;
        await OpenAsync(comment, resourceType, fallbackSpecialId, resourceName, mixSongId);
    }

    public async Task OpenAsync(
        KugouComment comment,
        string resourceType,
        string fallbackSpecialId,
        string resourceName,
        string? mixSongId = null)
    {
        if (IsLoading || IsSending) return;
        _resourceType = resourceType;
        _specialId = FirstNonEmpty(comment.SpecialChildId, comment.SpecialId, fallbackSpecialId);
        _threadId = FirstNonEmpty(comment.Tid, comment.Id);
        _resourceName = resourceName;
        _mixSongId = mixSongId;
        TargetCommentId = FirstNonEmpty(comment.Id, comment.Tid);
        TargetUserName = comment.UserName;
        ReplyTargetUserName = comment.UserName;
        TargetCommentText = comment.Content;
        _replyTargetId = "0";
        _replyTargetContent = comment.Content;
        IsReplyingToNestedComment = false;
        Draft = string.Empty;
        IsOpen = true;
        Replies.Clear();
        _page = 0;

        if (_specialId.Length == 0 || _threadId.Length == 0)
        {
            StatusMessage = "评论缺少楼层 ID，无法加载回复";
            CanLoadMore = false;
            return;
        }

        await LoadPageAsync(replace: true);
    }

    [RelayCommand]
    private void Back()
    {
        IsOpen = false;
    }

    [RelayCommand]
    private void ReplyToComment(KugouComment comment)
    {
        if (IsSending) return;
        if (string.IsNullOrWhiteSpace(comment.Id))
        {
            StatusMessage = "这条回复缺少评论 ID，无法定向回复";
            return;
        }

        _replyTargetId = comment.Id;
        _replyTargetContent = comment.Content;
        ReplyTargetUserName = comment.UserName;
        IsReplyingToNestedComment = true;
    }

    [RelayCommand]
    private void ReplyToRoot()
    {
        if (IsSending) return;
        _replyTargetId = "0";
        _replyTargetContent = TargetCommentText;
        ReplyTargetUserName = TargetUserName;
        IsReplyingToNestedComment = false;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsLoading) return;
        _page = 0;
        await LoadPageAsync(replace: true);
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (IsLoading || !CanLoadMore) return;
        await LoadPageAsync();
    }

    private async Task LoadPageAsync(bool replace = false)
    {
        if (IsLoading) return;
        IsLoading = true;
        var page = replace ? 1 : _page + 1;
        StatusMessage = "正在加载回复";
        try
        {
            var result = await MusicService.Client.GetFloorCommentsTypedAsync(
                _specialId, _threadId, _mixSongId, resourceType: _resourceType, page: page, pageSize: PageSize);
            MusicService.EnsureResponseSuccess(result.Raw, "获取评论回复失败");
            if (replace) Replies.Clear();
            foreach (var reply in result.Items) Replies.Add(reply);
            _page = page;
            CanLoadMore = Replies.Count < result.Total || result.Items.Count == PageSize;
            StatusMessage = Replies.Count == 0 ? "还没有回复，来发表第一条吧" : $"已加载 {Replies.Count}/{result.Total} 条回复";
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"加载回复失败：{ex.Message}";
            CanLoadMore = false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task SendAsync()
    {
        var content = Draft.Trim();
        if (content.Length == 0)
        {
            StatusMessage = "回复内容不能为空";
            return;
        }
        if (content.Length > 500)
        {
            StatusMessage = "回复不能超过 500 个字符";
            return;
        }
        if (!MusicService.IsLoggedIn)
        {
            StatusMessage = "请先登录酷狗账号，再回复评论";
            return;
        }
        if (IsLoading || IsSending) return;

        IsSending = true;
        try
        {
            var response = await MusicService.Client.InvokeRouteAsync(
                "/comment/floor/send",
                new System.Collections.Generic.Dictionary<string, object?>
                {
                    ["special_id"] = _specialId,
                    ["tid"] = _threadId,
                    ["resource_type"] = _resourceType,
                    ["mixsongid"] = _mixSongId,
                    ["name"] = _resourceName,
                    ["content"] = content,
                    ["pid"] = _replyTargetId,
                    ["is_t"] = _replyTargetId == "0" ? "1" : "0",
                    ["reply_user_name"] = IsReplyingToNestedComment ? ReplyTargetUserName : null,
                    ["reply_content"] = IsReplyingToNestedComment ? _replyTargetContent : null
                });
            MusicService.EnsureResponseSuccess(response, "回复评论失败");
            Draft = string.Empty;
            StatusMessage = "回复已提交";
            _page = 0;
            await LoadPageAsync(replace: true);
        }
        catch (System.Exception ex)
        {
            StatusMessage = $"回复评论失败：{ex.Message}";
        }
        finally
        {
            IsSending = false;
        }
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value)) return value;
        }
        return string.Empty;
    }
}
