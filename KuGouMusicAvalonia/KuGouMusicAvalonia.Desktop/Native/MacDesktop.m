#import <AppKit/AppKit.h>
#import <MediaPlayer/MediaPlayer.h>

typedef void (*PlaybackCommand)(int command, double position);

static PlaybackCommand commandCallback;
static NSMutableArray *commandTokens;
static NSData *cachedArtworkData;
static MPMediaItemArtwork *cachedArtwork;

bool VibeSetApplicationIcon(const unsigned char *bytes, int length)
{
    @autoreleasepool {
        if (bytes == NULL || length <= 0) {
            return false;
        }
        NSData *data = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        NSImage *image = [[NSImage alloc] initWithData:data];
        if (image == nil) {
            return false;
        }
        [NSApplication sharedApplication].applicationIconImage = image;
        return true;
    }
}

enum {
    CommandPlay = 1,
    CommandPause,
    CommandToggle,
    CommandNext,
    CommandPrevious,
    CommandSeek
};

static void RegisterCommand(MPRemoteCommand *command, int action)
{
    id token = [command addTargetWithHandler:^MPRemoteCommandHandlerStatus(MPRemoteCommandEvent *event) {
        double position = action == CommandSeek
            ? ((MPChangePlaybackPositionCommandEvent *)event).positionTime : 0;
        if (commandCallback == NULL) {
            return MPRemoteCommandHandlerStatusCommandFailed;
        }
        commandCallback(action, position);
        return MPRemoteCommandHandlerStatusSuccess;
    }];
    [commandTokens addObject:@[command, token]];
}

void VibeNowPlayingStart(PlaybackCommand callback)
{
    @autoreleasepool {
        if (commandTokens != nil) {
            return;
        }
        commandCallback = callback;
        commandTokens = [NSMutableArray array];
        MPRemoteCommandCenter *center = [MPRemoteCommandCenter sharedCommandCenter];
        RegisterCommand(center.playCommand, CommandPlay);
        RegisterCommand(center.pauseCommand, CommandPause);
        RegisterCommand(center.togglePlayPauseCommand, CommandToggle);
        RegisterCommand(center.nextTrackCommand, CommandNext);
        RegisterCommand(center.previousTrackCommand, CommandPrevious);
        RegisterCommand(center.changePlaybackPositionCommand, CommandSeek);
    }
}

void VibeNowPlayingUpdate(const char *title, const char *artist, double duration,
                          double position, bool playing, const unsigned char *artworkBytes,
                          int artworkLength)
{
    @autoreleasepool {
        MPNowPlayingInfoCenter *center = [MPNowPlayingInfoCenter defaultCenter];
        MPRemoteCommandCenter *commands = [MPRemoteCommandCenter sharedCommandCenter];
        BOOL hasSong = title != NULL;
        commands.playCommand.enabled = hasSong;
        commands.pauseCommand.enabled = hasSong;
        commands.togglePlayPauseCommand.enabled = hasSong;
        commands.nextTrackCommand.enabled = hasSong;
        commands.previousTrackCommand.enabled = hasSong;
        commands.changePlaybackPositionCommand.enabled = hasSong && duration > 0;

        if (!hasSong) {
            center.nowPlayingInfo = nil;
            center.playbackState = MPNowPlayingPlaybackStateStopped;
            return;
        }

        NSMutableDictionary *info = [@{
            MPMediaItemPropertyTitle: [NSString stringWithUTF8String:title],
            MPMediaItemPropertyArtist: [NSString stringWithUTF8String:artist],
            MPMediaItemPropertyPlaybackDuration: @(duration),
            MPNowPlayingInfoPropertyElapsedPlaybackTime: @(position),
            MPNowPlayingInfoPropertyPlaybackRate: @(playing ? 1.0 : 0.0)
        } mutableCopy];

        if (artworkBytes != NULL && artworkLength > 0) {
            NSData *data = [NSData dataWithBytes:artworkBytes length:(NSUInteger)artworkLength];
            if (![data isEqualToData:cachedArtworkData]) {
                cachedArtworkData = data;
                NSImage *image = [[NSImage alloc] initWithData:data];
                cachedArtwork = image == nil ? nil : [[MPMediaItemArtwork alloc]
                    initWithBoundsSize:image.size requestHandler:^NSImage *(CGSize size) {
                        return image;
                    }];
                if (image == nil) {
                    NSLog(@"Unable to decode macOS Now Playing artwork");
                }
            }
            if (cachedArtwork != nil) {
                info[MPMediaItemPropertyArtwork] = cachedArtwork;
            }
        } else {
            cachedArtworkData = nil;
            cachedArtwork = nil;
        }

        center.nowPlayingInfo = info;
        center.playbackState = playing ? MPNowPlayingPlaybackStatePlaying : MPNowPlayingPlaybackStatePaused;
    }
}

void VibeNowPlayingStop(void)
{
    @autoreleasepool {
        for (NSArray *entry in commandTokens) {
            [(MPRemoteCommand *)entry[0] removeTarget:entry[1]];
        }
        commandTokens = nil;
        commandCallback = NULL;
        cachedArtworkData = nil;
        cachedArtwork = nil;
        MPNowPlayingInfoCenter *center = [MPNowPlayingInfoCenter defaultCenter];
        center.nowPlayingInfo = nil;
        center.playbackState = MPNowPlayingPlaybackStateStopped;
    }
}
