using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;

namespace Amugram.Common
{
    internal static class PollPresentation
    {
        // The server controls visibility, including polls whose results stay hidden until closing.
        public static bool ShowResults(Poll poll) => poll.CanSeeResults;

        public static bool CanVote(Poll poll) => !poll.IsClosed && poll.VoteRestrictionReason == null
            && (!poll.Options.Any(option => option.IsChosen)
                || (poll.Type is PollTypeRegular && poll.AllowsRevoting));

        // TDLib request/quiz/order fields use indices into the original Options array.
        // PollOption.Id is an opaque string, not the integer accepted by SetPollAnswer.
        public static int AnswerIndex(Poll poll, PollOption option)
        {
            for (int i = 0; i < poll.Options.Count; i++)
                if (poll.Options[i].Id == option.Id) return i;
            return -1;
        }

        public static IList<PollOption> OrderedOptions(Poll poll)
        {
            var result = new List<PollOption>();
            var seen = new HashSet<int>();
            if (poll.OptionOrder != null)
                foreach (var index in poll.OptionOrder)
                    if (index >= 0 && index < poll.Options.Count && seen.Add(index)) result.Add(poll.Options[index]);
            for (int i = 0; i < poll.Options.Count; i++)
                if (seen.Add(i)) result.Add(poll.Options[i]);
            return result;
        }
    }
}
