data remove storage longloop:main Stopped
data remove storage longloop:main StoppedBy
schedule clear longloop_main:a
schedule clear longloop_main:b
schedule clear longloop_main:c
schedule function longloop_main:0 1t append
schedule function longloop_main:3 1t append
schedule function longloop_main:4 1t append
schedule function longloop_main:5 1t append
say longloop: resumed. Its load operation runs again at the next tick.
