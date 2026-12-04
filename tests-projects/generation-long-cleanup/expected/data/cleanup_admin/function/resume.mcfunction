data remove storage cleanup:main Stopped
data remove storage cleanup:main StoppedBy
schedule clear cleanup_main:a
schedule clear cleanup_main:b
schedule clear cleanup_main:c
schedule function cleanup_main:0 1t append
schedule function cleanup_main:3 1t append
schedule function cleanup_main:4 1t append
schedule function cleanup_main:5 1t append
say cleanup: resumed. Its load operation runs again at the next tick.
