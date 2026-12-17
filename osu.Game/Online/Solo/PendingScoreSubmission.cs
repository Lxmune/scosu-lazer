// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using osu.Game.Replays.Legacy;

namespace osu.Game.Online.Solo
{
    /// <summary>
    /// A solo score submission saved to disk by <see cref="ScoreSubmissionQueue"/> until the server has it.
    /// </summary>
    public class PendingScoreSubmission
    {
        /// <summary>
        /// The score token the play was started with.
        /// </summary>
        [JsonProperty("token")]
        public long Token { get; set; }

        /// <summary>
        /// The player who made the play: only their login submits it.
        /// </summary>
        [JsonProperty("user_id")]
        public int UserId { get; set; }

        [JsonProperty("beatmap_id")]
        public int BeatmapId { get; set; }

        /// <summary>
        /// The beatmap's name, for notifications.
        /// </summary>
        [JsonProperty("beatmap_title")]
        public string BeatmapTitle { get; set; } = string.Empty;

        /// <summary>
        /// The submission request's body, exactly as first sent.
        /// </summary>
        [JsonProperty("score")]
        public string ScoreJson { get; set; } = string.Empty;

        /// <summary>
        /// The replay's frames as scosu's replay upload takes them, if the play has any.
        /// </summary>
        [JsonProperty("replay")]
        public string? ReplayJson { get; set; }

        [JsonProperty("created_at")]
        public DateTimeOffset CreatedAt { get; set; }

        [JsonProperty("next_attempt_at")]
        public DateTimeOffset NextAttemptAt { get; set; }

        /// <summary>
        /// Retries so far (the first submission, made by the player screen, isn't counted).
        /// </summary>
        [JsonProperty("attempts")]
        public int Attempts { get; set; }

        /// <summary>
        /// <paramref name="frames"/> as scosu's replay upload takes them (<c>{"frames":[[time,x,y,buttons],…]}</c>), for <see cref="ReplayJson"/>.
        /// </summary>
        /// <remarks>
        /// Written value by value: an hour-long play has hundreds of thousands of frames, and building objects for them first
        /// would allocate several times the replay's size just as the play ends.
        /// </remarks>
        public static string SerializeReplay(IEnumerable<LegacyReplayFrame> frames)
        {
            var text = new StringWriter();

            using (var writer = new JsonTextWriter(text))
            {
                writer.WriteStartObject();
                writer.WritePropertyName("frames");
                writer.WriteStartArray();

                foreach (var frame in frames)
                {
                    writer.WriteStartArray();
                    writer.WriteValue(frame.Time);
                    writer.WriteValue(frame.MouseX);
                    writer.WriteValue(frame.MouseY);
                    writer.WriteValue((int)frame.ButtonState);
                    writer.WriteEndArray();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            return text.ToString();
        }
    }
}
