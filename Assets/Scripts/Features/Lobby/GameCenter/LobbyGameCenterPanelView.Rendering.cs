using System;
using System.Collections.Generic;
using BlockBlast.Features.PlayerData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlockBlast.Features.Lobby.GameCenter
{
    public sealed partial class LobbyGameCenterPanelView
    {
        private static readonly Color SyncedBadgeBgColor = new Color(0.796f, 0.953f, 0.682f, 1f);
        private static readonly Color SyncedBadgeTextColor = new Color(0.145f, 0.525f, 0.169f, 1f);
        private static readonly Color OfflineBadgeBgColor = new Color(1.0f, 0.902f, 0.639f, 1f);
        private static readonly Color OfflineBadgeTextColor = new Color(0.478f, 0.294f, 0.0f, 1f);
        private static readonly Color ErrorBadgeBgColor = new Color(1.0f, 0.827f, 0.804f, 1f);
        private static readonly Color ErrorBadgeTextColor = new Color(0.620f, 0.157f, 0.125f, 1f);
        private static readonly Color NeutralBadgeBgColor = new Color(0.969f, 0.875f, 0.733f, 1f);
        private static readonly Color NeutralBadgeTextColor = new Color(0.314f, 0.173f, 0.118f, 1f);
        private static readonly Color PositiveTrendBgColor = new Color(0.843f, 0.961f, 0.780f, 1f);
        private static readonly Color PositiveTrendColor = new Color(0.118f, 0.478f, 0.149f, 1f);
        private static readonly Color NegativeTrendBgColor = new Color(1.0f, 0.843f, 0.824f, 1f);
        private static readonly Color NegativeTrendColor = new Color(0.725f, 0.110f, 0.110f, 1f);
        private static readonly Color NeutralTrendBgColor = new Color(0.961f, 0.886f, 0.765f, 1f);
        private static readonly Color NeutralTrendColor = new Color(0.431f, 0.278f, 0.200f, 1f);

        public void Render(GameCenterViewData data)
        {
            if (data == null)
            {
                return;
            }

            LastRenderedData = data;

            // Overview stats (Hero + 2x2 grid)
            if (_bestScoreText != null) _bestScoreText.text = data.BestScoreText;
            if (_avgScoreText != null) _avgScoreText.text = data.AverageScoreText;
            if (_totalGamesText != null) _totalGamesText.text = data.TotalGamesText;
            if (_totalLinesText != null) _totalLinesText.text = data.TotalLinesText;
            if (_totalBlocksText != null) _totalBlocksText.text = data.TotalBlocksText;
            if (_bestComboText != null) _bestComboText.text = FormatComboText(data.BestComboText);

            // Weekly & trend badge
            if (_thisWeekScoreText != null) _thisWeekScoreText.text = data.CurrentWeekScoreText;
            if (_lastWeekScoreText != null) _lastWeekScoreText.text = data.PreviousWeekScoreText;
            RenderPerformanceTrend(data.PerformanceTrendText);

            // Core stats
            if (_linesPerGameText != null) _linesPerGameText.text = data.LinesPerGameText;
            if (_linesPerBlockText != null) _linesPerBlockText.text = data.LinesPerBlockText;

            // Recent insight
            if (_recentInsightText != null) _recentInsightText.text = data.RecentInsightText;

            // Sync status badge
            RenderSyncStatus(data.State, data.SyncStatusText);

            // Tab count pill & Achievement summary
            UpdateAchievementsTabText(data);
            RenderAchievementSummary(data);

            // Recent 7 games bars
            if (_recentBars != null && data.RecentGames != null)
            {
                int count = Mathf.Min(_recentBars.Length, data.RecentGames.Count);
                for (int i = 0; i < count; i++)
                {
                    _recentBars[i]?.Bind(data.RecentGames[i]);
                }
            }

            // Highlights
            RenderHighlights(data.Highlights);

            // Achievements data-driven list
            RenderAchievements(data.Achievements);
        }

        private void UpdateTabVisual(Button tabButton, Image background, TMP_Text explicitLabel, bool isSelected)
        {
            if (background != null)
            {
                if (isSelected)
                {
                    if (_activeTabSprite != null)
                    {
                        background.sprite = _activeTabSprite;
                    }
                    background.color = ActiveTabBgColor;
                }
                else
                {
                    if (_inactiveTabSprite != null)
                    {
                        background.sprite = _inactiveTabSprite;
                        background.color = Color.white;
                    }
                    else
                    {
                        background.color = InactiveTabTransparentColor;
                    }
                }
            }

            var label = explicitLabel != null
                ? explicitLabel
                : (tabButton != null ? tabButton.GetComponentInChildren<TMP_Text>(true) : null);
            if (label != null)
            {
                label.color = isSelected ? ActiveTabTextColor : InactiveTabTextColor;
            }
        }

        private void UpdateAchievementsCountBadgeVisual(bool isAchievementsSelected)
        {
            if (_achievementsTabCountBadgeImage != null)
            {
                _achievementsTabCountBadgeImage.color = isAchievementsSelected
                    ? ActiveCountBadgeBgColor
                    : InactiveCountBadgeBgColor;
            }

            if (_achievementsTabCountText != null)
            {
                _achievementsTabCountText.color = isAchievementsSelected
                    ? ActiveTabTextColor
                    : InactiveCountTextColor;
            }
        }

        private void UpdateAchievementsTabText(GameCenterViewData data)
        {
            var label = _achievementsTabLabel != null
                ? _achievementsTabLabel
                : (_achievementsTabButton != null ? _achievementsTabButton.GetComponentInChildren<TMP_Text>(true) : null);

            if (_achievementsTabCountText != null)
            {
                if (label != null)
                {
                    label.text = "AWARDS";
                }

                bool hasCount = data.TotalAchievementsCount > 0;
                if (_achievementsTabCountBadgeImage != null)
                {
                    _achievementsTabCountBadgeImage.gameObject.SetActive(hasCount);
                }

                _achievementsTabCountText.gameObject.SetActive(hasCount);
                _achievementsTabCountText.text = hasCount
                    ? $"{data.UnlockedAchievementsCount}/{data.TotalAchievementsCount}"
                    : string.Empty;
                UpdateAchievementsCountBadgeVisual(_activeTab == GameCenterTab.Achievements);
                return;
            }

            if (label != null)
            {
                label.text = data.TotalAchievementsCount > 0
                    ? $"AWARDS ({data.UnlockedAchievementsCount}/{data.TotalAchievementsCount})"
                    : "AWARDS";
            }
        }

        private void RenderPerformanceTrend(string trendText)
        {
            if (_performanceTrendText == null)
            {
                return;
            }

            bool hasTrend = !string.IsNullOrEmpty(trendText);
            if (_performanceTrendBadgeRoot != null)
            {
                _performanceTrendBadgeRoot.SetActive(hasTrend);
            }

            _performanceTrendText.gameObject.SetActive(hasTrend);
            _performanceTrendText.text = hasTrend ? trendText : string.Empty;

            if (!hasTrend)
            {
                return;
            }

            Color bgColor;
            Color textColor;
            if (trendText.StartsWith("+", StringComparison.Ordinal))
            {
                bgColor = PositiveTrendBgColor;
                textColor = PositiveTrendColor;
            }
            else if (trendText.StartsWith("-", StringComparison.Ordinal))
            {
                bgColor = NegativeTrendBgColor;
                textColor = NegativeTrendColor;
            }
            else
            {
                bgColor = NeutralTrendBgColor;
                textColor = NeutralTrendColor;
            }

            if (_performanceTrendBadgeImage != null)
            {
                _performanceTrendBadgeImage.color = bgColor;
            }

            _performanceTrendText.color = textColor;
        }

        private void RenderAchievementSummary(GameCenterViewData data)
        {
            float fill = Mathf.Clamp01(data.AchievementSummaryFill);

            if (_achievementSummaryCountText != null)
            {
                _achievementSummaryCountText.text = data.AchievementSummaryText;
            }

            if (_achievementSummaryPercentText != null)
            {
                _achievementSummaryPercentText.text = $"{Mathf.RoundToInt(fill * 100f)}%";
            }

            if (_achievementSummaryFillBar != null)
            {
                _achievementSummaryFillBar.gameObject.SetActive(fill > 0f);
                var minAnchor = _achievementSummaryFillBar.anchorMin;
                minAnchor.x = 0f;
                _achievementSummaryFillBar.anchorMin = minAnchor;
                var maxAnchor = _achievementSummaryFillBar.anchorMax;
                maxAnchor.x = fill;
                _achievementSummaryFillBar.anchorMax = maxAnchor;
                _achievementSummaryFillBar.offsetMin = new Vector2(0f, _achievementSummaryFillBar.offsetMin.y);
                _achievementSummaryFillBar.offsetMax = new Vector2(0f, _achievementSummaryFillBar.offsetMax.y);
            }
        }

        private void RenderSyncStatus(GameCenterPresentationState state, string syncStatusText)
        {
            if (_statusText == null)
            {
                return;
            }

            bool hasStatus = !string.IsNullOrEmpty(syncStatusText);
            if (_syncStatusBadgeRoot != null)
            {
                _syncStatusBadgeRoot.SetActive(hasStatus);
            }

            _statusText.gameObject.SetActive(hasStatus);
            _statusText.text = hasStatus ? syncStatusText : string.Empty;

            if (!hasStatus)
            {
                return;
            }

            ResolveStatusColors(state, syncStatusText, out Color bgColor, out Color textColor);
            if (_syncStatusBadgeImage != null)
            {
                _syncStatusBadgeImage.color = bgColor;
            }

            if (_syncStatusDotImage != null)
            {
                _syncStatusDotImage.color = textColor;
            }

            _statusText.color = textColor;
        }

        private static void ResolveStatusColors(
            GameCenterPresentationState state,
            string syncStatusText,
            out Color bgColor,
            out Color textColor)
        {
            if (state == GameCenterPresentationState.Error)
            {
                bgColor = ErrorBadgeBgColor;
                textColor = ErrorBadgeTextColor;
                return;
            }

            if (state == GameCenterPresentationState.OfflineCached ||
                syncStatusText.IndexOf("Offline", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bgColor = OfflineBadgeBgColor;
                textColor = OfflineBadgeTextColor;
                return;
            }

            if (state == GameCenterPresentationState.Ready &&
                string.Equals(syncStatusText, "Synced", StringComparison.OrdinalIgnoreCase))
            {
                bgColor = SyncedBadgeBgColor;
                textColor = SyncedBadgeTextColor;
                return;
            }

            bgColor = NeutralBadgeBgColor;
            textColor = NeutralBadgeTextColor;
        }

        private void RenderHighlights(IReadOnlyList<InsightCardViewData> highlights)
        {
            if (highlights != null && highlights.Count > 0)
            {
                if (_highlight1Card != null)
                {
                    _highlight1Card.SetActive(true);
                    if (_highlight1Title != null) _highlight1Title.text = highlights[0].Title.ToUpperInvariant();
                    if (_highlight1Desc != null) _highlight1Desc.text = highlights[0].Description;
                    ApplyHighlightIcon(_highlight1IconImage, highlights[0]);
                }

                if (_highlight2Card != null)
                {
                    if (highlights.Count > 1)
                    {
                        _highlight2Card.SetActive(true);
                        if (_highlight2Title != null) _highlight2Title.text = highlights[1].Title.ToUpperInvariant();
                        if (_highlight2Desc != null) _highlight2Desc.text = highlights[1].Description;
                        ApplyHighlightIcon(_highlight2IconImage, highlights[1]);
                    }
                    else
                    {
                        _highlight2Card.SetActive(false);
                    }
                }
            }
            else
            {
                if (_highlight1Card != null) _highlight1Card.SetActive(false);
                if (_highlight2Card != null) _highlight2Card.SetActive(false);
            }
        }

        private void ApplyHighlightIcon(Image iconImage, InsightCardViewData insight)
        {
            if (iconImage == null)
            {
                return;
            }

            Sprite resolved = ResolveHighlightIcon(insight);
            if (resolved != null)
            {
                iconImage.sprite = resolved;
                iconImage.enabled = true;
            }
        }

        private Sprite ResolveHighlightIcon(InsightCardViewData insight)
        {
            if (string.Equals(insight.InsightId, AchievementCatalog.Insights.BestComboNextGoal, StringComparison.OrdinalIgnoreCase))
            {
                return _highlightLightningIcon != null ? _highlightLightningIcon : _highlightStarIcon;
            }

            if (string.Equals(insight.InsightId, AchievementCatalog.Insights.NewPersonalBestThisWeek, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(insight.InsightId, AchievementCatalog.Insights.PersonalBestBreakCount, StringComparison.OrdinalIgnoreCase))
            {
                return _highlightTrophyIcon != null ? _highlightTrophyIcon : _highlightStarIcon;
            }

            return _highlightStarIcon != null ? _highlightStarIcon : _achievementStarIcon;
        }

        private void RenderAchievements(IReadOnlyList<AchievementRowViewData> achievements)
        {
            if (achievements == null || _achievementRowTemplate == null)
            {
                return;
            }

            var container = _achievementRowsContainer != null
                ? _achievementRowsContainer
                : _achievementRowTemplate.transform.parent;

            int previousCount = _spawnedAchievementRows.Count;
            while (_spawnedAchievementRows.Count < achievements.Count)
            {
                var newRow = Instantiate(_achievementRowTemplate, container);
                newRow.gameObject.SetActive(true);
                _spawnedAchievementRows.Add(newRow);
            }

            for (int i = 0; i < _spawnedAchievementRows.Count; i++)
            {
                if (i < achievements.Count)
                {
                    _spawnedAchievementRows[i].gameObject.SetActive(true);
                    _spawnedAchievementRows[i].Bind(achievements[i], ResolveAchievementIcon(achievements[i]));
                }
                else
                {
                    _spawnedAchievementRows[i].gameObject.SetActive(false);
                }
            }

            if (_spawnedAchievementRows.Count != previousCount && container is RectTransform containerRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(containerRect);
            }
        }

        private Sprite ResolveAchievementIcon(AchievementRowViewData row)
        {
            if (string.Equals(row.Id, AchievementCatalog.FirstSteps, StringComparison.OrdinalIgnoreCase))
            {
                return _achievementCalendarIcon != null ? _achievementCalendarIcon : _achievementStarIcon;
            }

            if (string.Equals(row.Id, AchievementCatalog.BlockVeteran, StringComparison.OrdinalIgnoreCase))
            {
                return _achievementCalendarIcon != null ? _achievementCalendarIcon : _achievementBlocksIcon;
            }

            if (string.Equals(row.Group, "Blocks", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(row.Group, "Lines", StringComparison.OrdinalIgnoreCase))
            {
                return _achievementBlocksIcon != null ? _achievementBlocksIcon : _achievementStarIcon;
            }

            if (string.Equals(row.Group, "Games", StringComparison.OrdinalIgnoreCase))
            {
                return _achievementCalendarIcon != null ? _achievementCalendarIcon : _achievementStarIcon;
            }

            if (string.Equals(row.Group, "Score", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(row.Group, "Milestone", StringComparison.OrdinalIgnoreCase))
            {
                return _achievementTrophyIcon != null ? _achievementTrophyIcon : _achievementStarIcon;
            }

            if (string.Equals(row.Group, "Combo", StringComparison.OrdinalIgnoreCase))
            {
                return _achievementStarIcon != null ? _achievementStarIcon : _achievementTrophyIcon;
            }

            return _achievementBlocksIcon != null ? _achievementBlocksIcon : _achievementStarIcon;
        }

        private static string FormatComboText(string bestComboText)
        {
            if (string.IsNullOrEmpty(bestComboText))
            {
                return "x0";
            }

            return bestComboText.StartsWith("x", StringComparison.OrdinalIgnoreCase)
                ? bestComboText
                : $"x{bestComboText}";
        }
    }
}
