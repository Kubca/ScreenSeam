using ScreenSeam.LockScreen;

return args switch
{
    ["--draw"] => LockWindows.ShowPictures(),
    [var user] => SessionStarter.StartInLockedSession(user),
    _ => 2,
};
