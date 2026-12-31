// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Framework.Localisation;

namespace osu.Game.Localisation
{
    public static class ScosuCollectionPicksStrings
    {
        private const string prefix = @"osu.Game.Resources.Localisation.ScosuCollectionPicks";

        /// <summary>
        /// "Efficiency"
        /// </summary>
        public static LocalisableString Efficiency => new TranslatableString(getKey(@"efficiency"), @"Efficiency");

        /// <summary>
        /// "Total gain"
        /// </summary>
        public static LocalisableString TotalGain => new TranslatableString(getKey(@"total_gain"), @"Total gain");

        /// <summary>
        /// "Easiest first"
        /// </summary>
        public static LocalisableString EasiestFirst => new TranslatableString(getKey(@"easiest_first"), @"Easiest first");

        /// <summary>
        /// "All"
        /// </summary>
        public static LocalisableString All => new TranslatableString(getKey(@"all"), @"All");

        /// <summary>
        /// "Near FC"
        /// </summary>
        public static LocalisableString NearFc => new TranslatableString(getKey(@"near_fc"), @"Near FC");

        /// <summary>
        /// "Improve"
        /// </summary>
        public static LocalisableString Improve => new TranslatableString(getKey(@"improve"), @"Improve");

        /// <summary>
        /// "New"
        /// </summary>
        public static LocalisableString New => new TranslatableString(getKey(@"new"), @"New");

        /// <summary>
        /// "Other"
        /// </summary>
        public static LocalisableString Other => new TranslatableString(getKey(@"other"), @"Other");

        /// <summary>
        /// "Estimates for playing without mods. Click mods to estimate a combination."
        /// </summary>
        public static LocalisableString NoModsHint => new TranslatableString(getKey(@"no_mods_hint"), @"Estimates for playing without mods. Click mods to estimate a combination.");

        /// <summary>
        /// "Working out your picks..."
        /// </summary>
        public static LocalisableString Loading => new TranslatableString(getKey(@"loading"), @"Working out your picks...");

        /// <summary>
        /// "Sign in to see personalised Smart Picks for this collection."
        /// </summary>
        public static LocalisableString SignIn => new TranslatableString(getKey(@"sign_in"), @"Sign in to see personalised Smart Picks for this collection.");

        /// <summary>
        /// "Couldn't load Smart Picks for this collection."
        /// </summary>
        public static LocalisableString LoadFailed => new TranslatableString(getKey(@"load_failed"), @"Couldn't load Smart Picks for this collection.");

        /// <summary>
        /// "Evaluate more"
        /// </summary>
        public static LocalisableString EvaluateMore => new TranslatableString(getKey(@"evaluate_more"), @"Evaluate more");

        /// <summary>
        /// "Nothing left to gain here with these mods. Try other mods, or come back after adding maps."
        /// </summary>
        public static LocalisableString NothingLeft => new TranslatableString(getKey(@"nothing_left"), @"Nothing left to gain here with these mods. Try other mods, or come back after adding maps.");

        /// <summary>
        /// "usual accuracy"
        /// </summary>
        public static LocalisableString UsualAccuracy => new TranslatableString(getKey(@"usual_accuracy"), @"usual accuracy");

        /// <summary>
        /// "assumed accuracy"
        /// </summary>
        public static LocalisableString AssumedAccuracy => new TranslatableString(getKey(@"assumed_accuracy"), @"assumed accuracy");

        /// <summary>
        /// "usual stars"
        /// </summary>
        public static LocalisableString UsualStars => new TranslatableString(getKey(@"usual_stars"), @"usual stars");

        /// <summary>
        /// "mods"
        /// </summary>
        public static LocalisableString Mods => new TranslatableString(getKey(@"mods"), @"mods");

        /// <summary>
        /// "No mod"
        /// </summary>
        public static LocalisableString NoMod => new TranslatableString(getKey(@"no_mod"), @"No mod");

        /// <summary>
        /// "Not played yet"
        /// </summary>
        public static LocalisableString NotPlayed => new TranslatableString(getKey(@"not_played"), @"Not played yet");

        /// <summary>
        /// "A full combo would beat your score"
        /// </summary>
        public static LocalisableString FullCombo => new TranslatableString(getKey(@"full_combo"), @"A full combo would beat your score");

        /// <summary>
        /// "Worth another play"
        /// </summary>
        public static LocalisableString WorthAnotherPlay => new TranslatableString(getKey(@"worth_another_play"), @"Worth another play");

        /// <summary>
        /// "above your usual stars"
        /// </summary>
        public static LocalisableString AboveYourUsualStars => new TranslatableString(getKey(@"above_your_usual_stars"), @"above your usual stars");

        /// <summary>
        /// "Not installed: open its beatmap page"
        /// </summary>
        public static LocalisableString NotInstalledOpenItsBeatmapPage => new TranslatableString(getKey(@"not_installed_open_its_beatmap_page"), @"Not installed: open its beatmap page");

        /// <summary>
        /// "Play in song select"
        /// </summary>
        public static LocalisableString PlayInSongSelect => new TranslatableString(getKey(@"play_in_song_select"), @"Play in song select");

        /// <summary>
        /// "Estimates for playing with {0}. Click mods to add or remove them."
        /// </summary>
        public static LocalisableString ModsHint(string mods) => new TranslatableString(getKey(@"mods_hint"), @"Estimates for playing with {0}. Click mods to add or remove them.", mods);

        /// <summary>
        /// "Checked {0} of {1} map|Checked {0} of {1} maps"
        /// </summary>
        public static LocalisableString Checked(int checkedCount, int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"checked"), @"Checked {0} of {1} map|Checked {0} of {1} maps", checkedCount, count), count, '|');

        /// <summary>
        /// "{0:N0} map couldn't be estimated|{0:N0} maps couldn't be estimated"
        /// </summary>
        public static LocalisableString Unavailable(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"unavailable"), @"{0:N0} map couldn't be estimated|{0:N0} maps couldn't be estimated", count), count, '|');

        /// <summary>
        /// "Nothing to gain in the first {0} map checked. Evaluate more to keep looking.|Nothing to gain in the first {0} maps checked. Evaluate more to keep looking."
        /// </summary>
        public static LocalisableString NoGain(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"no_gain"), @"Nothing to gain in the first {0} map checked. Evaluate more to keep looking.|Nothing to gain in the first {0} maps checked. Evaluate more to keep looking.", count), count, '|');

        /// <summary>
        /// "potential from {0:N0} pick|potential from {0:N0} picks"
        /// </summary>
        public static LocalisableString Potential(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"potential"), @"potential from {0:N0} pick|potential from {0:N0} picks", count), count, '|');

        /// <summary>
        /// "Not played yet: aim for a {0} FC"
        /// </summary>
        public static LocalisableString UnplayedTarget(string accuracy) => new TranslatableString(getKey(@"unplayed_target"), @"Not played yet: aim for a {0} FC", accuracy);

        /// <summary>
        /// "Worth a {0} FC"
        /// </summary>
        public static LocalisableString WorthFc(string accuracy) => new TranslatableString(getKey(@"worth_fc"), @"Worth a {0} FC", accuracy);

        /// <summary>
        /// "Beatmap #{0}"
        /// </summary>
        public static LocalisableString BeatmapId(long id) => new TranslatableString(getKey(@"beatmap_id"), @"Beatmap #{0}", id);

        /// <summary>
        /// "Only {0:N0} recent pass to go on, so these are rough estimates. Set a few more scores for sharper picks.|Only {0:N0} recent passes to go on, so these are rough estimates. Set a few more scores for sharper picks."
        /// </summary>
        public static LocalisableString Known(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"known"), @"Only {0:N0} recent pass to go on, so these are rough estimates. Set a few more scores for sharper picks.|Only {0:N0} recent passes to go on, so these are rough estimates. Set a few more scores for sharper picks.", count), count, '|');

        /// <summary>
        /// "No recent passes yet, so these are rough estimates. Set a few more scores for sharper picks."
        /// </summary>
        public static LocalisableString NoKnown => new TranslatableString(getKey(@"no_known"), @"No recent passes yet, so these are rough estimates. Set a few more scores for sharper picks.");

        /// <summary>
        /// "Only {0:N0} recent pass to go on, so these assume {1} accuracy. Set a few more scores for sharper picks.|Only {0:N0} recent passes to go on, so these assume {1} accuracy. Set a few more scores for sharper picks."
        /// </summary>
        public static LocalisableString KnownAccuracy(int count, string accuracy) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"known_accuracy"), @"Only {0:N0} recent pass to go on, so these assume {1} accuracy. Set a few more scores for sharper picks.|Only {0:N0} recent passes to go on, so these assume {1} accuracy. Set a few more scores for sharper picks.", count, accuracy), count, '|');

        /// <summary>
        /// "No recent passes yet, so these assume {0} accuracy. Set a few more scores for sharper picks."
        /// </summary>
        public static LocalisableString NoKnownAccuracy(string accuracy) => new TranslatableString(getKey(@"no_known_accuracy"), @"No recent passes yet, so these assume {0} accuracy. Set a few more scores for sharper picks.", accuracy);

        /// <summary>
        /// "{0:N0} miss away from an FC|{0:N0} misses away from an FC"
        /// </summary>
        public static LocalisableString Distance(int count) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"distance"), @"{0:N0} miss away from an FC|{0:N0} misses away from an FC", count), count, '|');

        /// <summary>
        /// "Close to an FC"
        /// </summary>
        public static LocalisableString CloseDistance => new TranslatableString(getKey(@"close_distance"), @"Close to an FC");

        /// <summary>
        /// "{0:N0} miss away from an FC at {1}|{0:N0} misses away from an FC at {1}"
        /// </summary>
        public static LocalisableString DistanceAt(int count, string accuracy) => new ScosuPluralisableString(
            new TranslatableString(getKey(@"distance_at"), @"{0:N0} miss away from an FC at {1}|{0:N0} misses away from an FC at {1}", count, accuracy), count, '|');

        /// <summary>
        /// "Close to an FC at {0}"
        /// </summary>
        public static LocalisableString CloseDistanceAt(string accuracy) => new TranslatableString(getKey(@"close_distance_at"), @"Close to an FC at {0}", accuracy);

        /// <summary>
        /// "An FC at your best {0} beats your score"
        /// </summary>
        public static LocalisableString OwnAccuracyHint(string accuracy) => new TranslatableString(getKey(@"own_accuracy_hint"), @"An FC at your best {0} beats your score", accuracy);

        /// <summary>
        /// "An FC at an assumed {0} beats your score"
        /// </summary>
        public static LocalisableString AssumedAccuracyHint(string accuracy) => new TranslatableString(getKey(@"assumed_accuracy_hint"), @"An FC at an assumed {0} beats your score", accuracy);

        /// <summary>
        /// "An FC at your usual {0} beats your score"
        /// </summary>
        public static LocalisableString UsualAccuracyHint(string accuracy) => new TranslatableString(getKey(@"usual_accuracy_hint"), @"An FC at your usual {0} beats your score", accuracy);

        /// <summary>
        /// "No Near FC picks here. Choose All to see the rest."
        /// </summary>
        public static LocalisableString NoNearFcPicks => new TranslatableString(getKey(@"no_near_fc_picks"), @"No Near FC picks here. Choose All to see the rest.");

        /// <summary>
        /// "No Improve picks here. Choose All to see the rest."
        /// </summary>
        public static LocalisableString NoImprovePicks => new TranslatableString(getKey(@"no_improve_picks"), @"No Improve picks here. Choose All to see the rest.");

        /// <summary>
        /// "No New picks here. Choose All to see the rest."
        /// </summary>
        public static LocalisableString NoNewPicks => new TranslatableString(getKey(@"no_new_picks"), @"No New picks here. Choose All to see the rest.");

        private static string getKey(string key) => $@"{prefix}:{key}";
    }
}
