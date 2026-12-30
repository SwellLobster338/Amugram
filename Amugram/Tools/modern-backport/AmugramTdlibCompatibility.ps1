function ConvertTo-AmugramCompatibleSource {
    param([string]$RelativePath, [string]$WorkingText, [string]$BaselineText)

    $text = $WorkingText.Replace("`r`n", "`n")
    $baseline = $BaselineText.Replace("`r`n", "`n")
    function Replace-OneCompatibilityMatch([string]$source, [string]$pattern, [string]$replacement) {
        $matches = [regex]::Matches($source, $pattern)
        if ($matches.Count -eq 1) {
            return [regex]::Replace($source, $pattern, [System.Text.RegularExpressions.MatchEvaluator]{ param($match) $replacement })
        }
        if ($matches.Count -gt 1) { throw "Expected one compatibility match in $RelativePath for $pattern" }

        # A working tree may already contain the target API shape. In that case
        # the compatibility pass is a no-op, preserving surrounding local edits.
        $compactSource = [regex]::Replace($source, '\s+', '')
        $compactTarget = [regex]::Replace($replacement, '\s+', '')
        $targetMatches = [regex]::Matches($compactSource, [regex]::Escape($compactTarget))
        if ($targetMatches.Count -eq 1) { return $source }

        # Forum topic searches have account-specific query/offset variables in
        # the current page, so their expression text differs from the baseline
        # while the TDLib constructor shape is already the supported six-arg
        # overload. Accept that shape only for this known API migration.
        if ($RelativePath -eq 'Amugram/Amugram/Views/ForumTopicsPage.xaml.cs' -and
            $pattern -match 'new GetForumTopics') {
            $calls = [regex]::Matches($source, '(?s)new\s+GetForumTopics\(([^()]*)\)')
            if ($calls.Count -gt 0 -and @($calls | Where-Object { ($_.Groups[1].Value -split ',').Count -ne 6 -or $_.Groups[1].Value -match '\bfalse\b' }).Count -eq 0) { return $source }
        }
        if ($RelativePath -eq 'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs' -and
            $source -match 'ProtoService\.Send\(new LoadCommunityFullInfo\(id\)') {
            return $source
        }
        throw "Expected one legacy or already-compatible match in $RelativePath for $pattern"
    }
    function Restore-CompatibilitySection([string]$source, [string]$start, [string]$end) {
        $pattern = '(?s)' + [regex]::Escape($start) + '.*?(?=' + [regex]::Escape($end) + ')'
        $matches = [regex]::Matches($baseline, $pattern)
        if ($matches.Count -ne 1) { throw "Cannot locate baseline section in $RelativePath" }
        return Replace-OneCompatibilityMatch $source $pattern $matches[0].Value
    }

    switch ($RelativePath) {
        'Amugram/Amugram/Controls/Cells/ChatCell.xaml.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new GetForumTopics\(chatId, string\.Empty, 0, false, false, 0, 0, 0, 5\)' 'new GetForumTopics(chatId, string.Empty, 0, 0, 0, 5)'
        }
        'Amugram/Amugram/Views/ForumTopicsPage.xaml.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new GetForumTopics\(_chatId, query \?\? string\.Empty, 0, false, false, offsetDate, offsetMessageId, offsetForumTopicId, 100\)' 'new GetForumTopics(_chatId, query ?? string.Empty, offsetDate, offsetMessageId, offsetForumTopicId, 100)'
        }
        'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new GetForumTopics\(chat\.Id, search\.Text \?\? string\.Empty, 0, false, false, date, messageOffset, topicOffset, 50\)' 'new GetForumTopics(chat.Id, search.Text ?? string.Empty, date, messageOffset, topicOffset, 50)'
        }
        'Amugram/Amugram/Views/Popups/GiftMarketPopup.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new SearchGiftsForResale\(\s*new long\[\] \{ _giftId \}, string\.Empty, order, false,\s*false, true, false, false,\s*new UpgradedGiftAttributeId\[0\], _offset, 30\)' 'new SearchGiftsForResale(_giftId, order, false, true, new UpgradedGiftAttributeId[0], _offset, 30)'
        }
        'Amugram/Amugram/Views/Popups/CreateStoryPopup.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new PostStory\(chat\.Id, content, new InputStoryAreas\(areas\), options\.Caption, null, options\.PrivacySettings' 'new PostStory(chat.Id, content, new InputStoryAreas(areas), options.Caption, options.PrivacySettings'
            $text = [regex]::Replace($text, 'new AreaPosition\(', 'new StoryAreaPosition(')
        }
        'Amugram/Amugram/ViewModels/DialogViewModel.Messages.cs' {
            $text = Replace-OneCompatibilityMatch $text 'new InputTextQuote\(quote, new RichText\[0\], position\)' 'new InputTextQuote(quote, position)'
        }
        'Amugram/Amugram/Controls/Messages/MessageBubble.Rich.cs' {
            $text = Restore-CompatibilitySection $text '            if (block is PageBlockExpandableBlockQuote expandable)' '            if (block is PageBlockPullQuote pull)'
        }
        'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs' {
            # The older SDK has no GetCommunityFullInfo. Keep the compatible
            # load path and its associated failure handling.
            $baseline = $baseline.Replace('ProtoService.Send(new LoadCommunityFullInfo(id)', 'ProtoService.Send(new GetCommunityFullInfo(id)')
            $text = Restore-CompatibilitySection $text '                ProtoService.Send(new GetCommunityFullInfo(id)' '        private void HandleFullInfoLoadFailure('
            $text = $text.Replace('ProtoService.Send(new GetCommunityFullInfo(id)', 'ProtoService.Send(new LoadCommunityFullInfo(id)')
        }
        default { throw "Unknown compatibility source $RelativePath" }
    }
    return $text.Replace("`n", [Environment]::NewLine)
}
