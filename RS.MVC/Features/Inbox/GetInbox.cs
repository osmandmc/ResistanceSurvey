using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using RS.EF;
using RS.MVC.Applications;
using RS.MVC.Features.Articles;
using RS.MVC.Models;
using static RS.COMMON.Constants.Enums;

namespace RS.MVC.Features.Inbox
{
    /// <summary>
    /// Open, parsed articles for a month ("yyyy-MM"; empty = this month), or for the days From–To ("yyyy-MM-dd", both
    /// given; they win over the month), and optionally one source. Part: "draft" = with
    /// an AI draft (R11); "other" = the rest to review (no draft, not rejected by the AI); "notRelevant" = what the AI
    /// judged not relevant (R21); null = all.
    /// </summary>
    public record GetInboxQuery(string Month, string SourceId, string Next, string Part = null, string From = null, string To = null);

    /// <param name="Ai">The AI's verdict and reason; null when not assessed.</param>
    /// <param name="Draft">The AI draft's one-line summary ("company · protest type · city · date"); null without a draft.</param>
    /// <param name="Sibling">An article of the same days already linked to a case that looks like the same event (R29).</param>
    public record InboxItem(string ArticleId, string Title, string SourceId, string SourceName, DateTimeOffset? PublishedAt, string Url,
        AiRelevance Ai = null, string Draft = null, InboxSibling Sibling = null);

    public record InboxPage(IReadOnlyList<InboxItem> Items, string Next);

    /// <summary>
    /// Lists open articles from the pipeline. Articles already handled in the app (its database decides, D-010) are
    /// left out: the pipeline still lists them only because an outcome call failed, so the outcome is re-sent here.
    /// </summary>
    public class GetInboxHandler(RSDBContext db, IPipelineClient pipeline, OutcomeSender outcomes, SiblingFinder siblings)
    {
        public const int PageSize = 50;

        private static readonly TimeSpan TurkeyOffset = TimeSpan.FromHours(3);

        /// <exception cref="FormatException">Month is not "yyyy-MM", or From/To not "yyyy-MM-dd", or only one of them is given.</exception>
        /// <exception cref="ArgumentException">From is after To.</exception>
        public async Task<InboxPage> Handle(GetInboxQuery query)
        {
            var (from, to) = string.IsNullOrWhiteSpace(query.From) && string.IsNullOrWhiteSpace(query.To)
                ? MonthRange(query.Month)
                : DayRange(query.From, query.To);
            var (relevance, draft) = query.Part switch
            {
                // Not "notRelevant": a newer prompt may have rejected an article whose earlier draft is still stored.
                "draft" => ("other", "ready"),
                "other" => ("other", "none"),
                "notRelevant" => ("notRelevant", (string)null),
                _ => ((string)null, (string)null),
            };
            var page = await pipeline.ListArticlesAsync(new PipelineArticleQuery(
                from, to, query.SourceId, PageSize: PageSize, Next: query.Next, Relevance: relevance, Draft: draft));

            var ids = page.Items.Select(i => i.ArticleId).ToList();
            var handled = await db.News
                .Where(n => n.ArticleId != null && ids.Contains(n.ArticleId))
                .Select(n => new { n.Id, n.ArticleId, n.Status })
                .ToListAsync();

            foreach (var news in handled)
            {
                await ResendOutcomeAsync(news.Id, news.ArticleId, news.Status);
            }

            var handledIds = handled.Select(h => h.ArticleId).ToHashSet();
            var items = page.Items
                .Where(i => !handledIds.Contains(i.ArticleId))
                .Select(i => new InboxItem(i.ArticleId, i.Title, i.SourceId, SourceCatalog.Name(i.SourceId), i.PublishedAt, i.Url,
                    AiRelevance.From(i.Stages), AiRelevance.DraftSummary(i.Stages)))
                .ToList();
            var found = await siblings.FindAsync(items);
            items = items.Select(i => found.TryGetValue(i.ArticleId, out var sibling) ? i with { Sibling = sibling } : i).ToList();
            return new InboxPage(items, page.Next);
        }

        private async Task ResendOutcomeAsync(int newsId, string articleId, Status status)
        {
            if (status == Status.Passive)
            {
                await outcomes.TrySendAsync(articleId, new PipelineOutcomeRequest(PipelineOutcomeKind.Dismissed));
            }
            else if (status == Status.Linked)
            {
                var resistanceId = await db.ResistanceNews.Where(rn => rn.NewsId == newsId).Select(rn => (int?)rn.ResistanceId).FirstOrDefaultAsync();
                await outcomes.TrySendAsync(articleId, new PipelineOutcomeRequest(PipelineOutcomeKind.Digested, resistanceId));
            }
        }

        /// <summary>"yyyy-MM-dd" twice → the days from the first to the second, both included (#38).</summary>
        /// <exception cref="FormatException">Either is missing or not "yyyy-MM-dd".</exception>
        /// <exception cref="ArgumentException">From is after To.</exception>
        public static (DateOnly From, DateOnly To) DayRange(string from, string to)
        {
            var first = DateOnly.ParseExact(from ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);
            var last = DateOnly.ParseExact(to ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (first > last) throw new ArgumentException("'from' is after 'to'.");
            return (first, last);
        }

        /// <summary>"yyyy-MM" → first and last day; empty = the current month in Turkey.</summary>
        public static (DateOnly From, DateOnly To) MonthRange(string month)
        {
            var first = string.IsNullOrWhiteSpace(month)
                ? DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TurkeyOffset).DateTime)
                : DateOnly.ParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture);
            first = new DateOnly(first.Year, first.Month, 1);
            return (first, first.AddMonths(1).AddDays(-1));
        }
    }
}
