// Every sound the game asks for. The file name in Resources/Audio must match the id.
// An id with no file is a silent placeholder. To add variations: id_1, id_2, id_3 (picked at random).
public static class SoundList {
    public static readonly (string id, string what)[] Music = {
        ("menu", "Main menu (loops)"), ("lobby", "Picking sides (loops; uses menu if empty)"),
        ("match", "During the match (loops; match_1, match_2 = one picked per match)"),
        ("rush", "Last 60 s, double points (loops; keeps match if empty)"),
        ("win", "Your team won (plays once)"), ("lose", "Your team lost (plays once)"), ("draw", "Tie (plays once)"),
    };
    public static readonly (string id, string what)[] Sfx = {
        // menus and screens
        ("ui_click", "Any button"), ("pause_open", "Pause menu opens"), ("pause_close", "Pause menu closes"),
        ("inventory_open", "TAB inventory opens"), ("inventory_close", "Inventory closes"),
        ("map_open", "Big map opens"), ("map_close", "Big map closes"), ("flag_set", "Flag put on the map"),
        ("flag_reached", "You reach your flag"), ("lobby_change", "Lobby line-up changes"),
        // match
        ("match_start", "Match begins / intro"), ("rush_start", "Last-minute alarm"), ("countdown_tick", "Each of the last 10 s"),
        // movement
        ("footstep", "One step (add footstep_1..4)"), ("jump", "Jump"), ("land", "Landing"), ("teleport", "Arriving through a portal"),
        ("speed_boost", "Speed boost starts"), ("car_honk", "A car hits you"), ("car_engine", "Cars and train (loop)"),
        // package
        ("package_pickup", "You or someone picks up a package"), ("package_throw", "Pass to a teammate"),
        ("package_catch", "Catching a pass or loose package"), ("package_lost", "Package knocked away"),
        ("delivery_done", "Your team delivers"), ("delivery_enemy", "Postmen deliver (thieves hear this)"),
        ("stash_done", "Thieves stash in the Garage"), ("credits", "Credits gained"),
        // fighting
        ("slingshot_fire", "Stone leaves the slingshot"), ("dizzy", "Someone gets dizzy"), ("lunge", "Stork lunges"),
        ("peck_hit", "Peck connects"), ("tongue_attach", "Tongue grabs the package"), ("tongue_miss", "Tongue misses"),
        ("tongue_reel", "Tongue reeling (loop)"), ("reel_tap", "Thief taps E"), ("tongue_punch", "Postman swings"),
        ("punch_hit", "Punch lands"), ("tongue_steal", "Tongue wins"), ("tongue_break", "Tongue smashed"),
        // cowboys
        ("cowboy_ambush", "Cowboys appear"), ("struggle_start", "Tug of war starts"), ("struggle_loop", "Tug of war (loop)"),
        ("struggle_cue", "New key to press"), ("struggle_good", "Right key"), ("struggle_bad", "Wrong or late key"),
        ("struggle_win", "You keep the package"), ("struggle_lose", "Cowboy takes it"), ("smoke_bomb", "Cowboys vanish"),
        ("cowboy_stunned", "Chips stun a cowboy"),
        // gadgets
        ("claw_play", "Claw machine runs"), ("vending_buy", "Shady Stash vending"), ("prize_take", "Taking the gadget"),
        ("use_chips", "Opening chips"), ("use_stickygum", "Chewing sticky gum"), ("use_fakemare", "Drinking fake Mare"),
        ("use_phone", "Using the jammer phone"), ("use_bubblegum", "Chewing bubble gum"), ("use_energydrink", "Energy drink"),
        ("chips_smoke", "Chip smoke cloud"), ("gum_drop", "Gum trap dropped"), ("gum_stuck", "Stepping in gum"),
        ("bubble_shield", "Shield appears"), ("bubble_pop", "Shield ends"), ("shoes_on", "Magnetic shoes"),
        // hacking
        ("laptop_open", "Laptop comes out"), ("laptop_typing", "Hacking (loop)"), ("hacked", "Your signal is jammed"),
        ("hacked_loop", "Glitch noise while jammed (loop)"), ("signal_restored", "Signal back"), ("trace_complete", "Thieves traced"),
        // portals and ambience
        ("portal_warning", "Portal about to open"), ("portal_open", "Portal opens"), ("portal_loop", "Open portal hum (loop)"),
        ("portal_ambush", "Surprise portal"), ("ambient_city", "City background (loop)"), ("ambient_underground", "Cave background (loop)"),
    };
}
