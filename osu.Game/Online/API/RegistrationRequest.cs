// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace osu.Game.Online.API
{
    public class RegistrationRequest : OsuWebRequest
    {
        internal string Username = string.Empty;
        internal string Email = string.Empty;
        internal string Password = string.Empty;

        /// <summary>
        /// scosu: optional username of the player who invited this account.
        /// </summary>
        internal string Inviter = string.Empty;

        internal IEnumerable<(string key, string value)> BuildParameters()
        {
            yield return (@"user[username]", Username);
            yield return (@"user[user_email]", Email);
            yield return (@"user[password]", Password);

            // scosu: only send the inviter parameter when the player filled it in.
            string inviter = Inviter.Trim();
            if (!string.IsNullOrEmpty(inviter))
                yield return (@"user[inviter]", inviter);
        }

        protected override void PrePerform()
        {
            foreach (var (key, value) in BuildParameters())
                AddParameter(key, value);

            AddHeader(@"Accept", @"application/json");

            base.PrePerform();
        }

        public class RegistrationRequestErrors
        {
            /// <summary>
            /// An optional error message.
            /// </summary>
            public string? Message;

            /// <summary>
            /// An optional URL which the user should be directed towards to complete registration.
            /// </summary>
            public string? Redirect;

            public UserErrors? User;

            public class UserErrors
            {
                [JsonProperty("username")]
                public string[] Username = Array.Empty<string>();

                [JsonProperty("user_email")]
                public string[] Email = Array.Empty<string>();

                [JsonProperty("password")]
                public string[] Password = Array.Empty<string>();

                // scosu: field errors for the optional inviter username.
                [JsonProperty("inviter")]
                public string[] Inviter = Array.Empty<string>();
            }
        }
    }
}
