public enum EventID
{

    NONE,
    //HOME SCRENE
    CHANGE_COIN = 50,
    CHANGE_HEART = 51,
    CHANGE_ACORN = 52,
    POPUP_OPENED = 53,
    POPUP_CLOSED = 54,
    CHANGE_BOOSTER = 55,

    LEVEL_COMPLETE = 201,
    RING_BROKEN = 202, // param: the RotateRings.Piece that broke (already marked IsBroken, destroyed right after)

}
