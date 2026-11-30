namespace SundownCounty.NPC
{
    /// <summary>
    /// Civilian dialogue (shown as speech bubbles until recorded voice lines exist).
    /// Grouped by situation; personality picks tone where it matters.
    /// </summary>
    public static class NPCLines
    {
        public static readonly string[] Greet =
        {
            "Nice day to not get arrested, huh?", "My cousin says the beach is haunted.", "You look like a guy who owes somebody money.",
            "Don't buy the hot dogs at the gas station.", "Sunny Mart's out of ice. Again.", "I saw a gator at the bus stop this morning.",
            "Is it me or is it hot?", "My landlord is a lizard. Literally.", "I'm not wearing pants under this. Have a good one!",
            "You lost? Everybody's lost here.",
        };
        /// <summary>The line armed civilians shout when they pull a gun (one recognisable catchphrase).</summary>
        public const string SignatureLine = "Wrong county, wrong day, homie!";
        public static readonly string[] Rude = { "Keep walkin', tourist.", "What're you lookin' at?", "Don't talk to me.", "Ugh. You again." };
        public static readonly string[] Bumped = { "Watch it, pal!", "Hey! I'm walkin' here!", "Rude!", "Excuse YOU!", "Ow, my coffee!" };
        public static readonly string[] Provoked = { "You wanna go? Let's go!", "Touch me again. I dare you.", "I got a cousin in the Navy!", "That's IT, buddy!" };
        public static readonly string[] Flee = { "AAAH! Not again!", "Somebody call my mom!", "This county, man!", "I KNEW I should've moved to Ohio!", "Run!", "Not today, Satan!" };
        public static readonly string[] Dodge = { "Whoa!", "Slow down, maniac!", "Sidewalk's for PEOPLE!", "Jeez!" };
        public static readonly string[] HitSurvived = { "MY HIP! I'm suing!", "Do you even have a license?!", "I felt that in my soul.", "My lawyer's gonna love you." };
        public static readonly string[] Carjacked = { "MY CAR! That's not even paid off!", "Take it! The brakes are bad anyway!", "Not the car! My lunch is in there!", "Thief! THIEF!" };
        public static readonly (string, string)[] Conversations =
        {
            ("Did you hear about Don Culo?", "Shh! He hears everything."),
            ("Gator got into the Sunny Mart again.", "Third time this week."),
            ("You going to the pier tonight?", "Only if the wheel stops squeaking."),
            ("My ex works at the gun store.", "So THAT'S why you shop online."),
            ("Hot enough for ya?", "Don't. Don't start."),
            ("I'm thinking of getting a boat.", "You can't even swim, Gary."),
        };
    }
}
