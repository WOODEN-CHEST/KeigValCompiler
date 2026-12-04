data remove storage endless:main Stopped
data remove storage endless:main StoppedBy
schedule clear endless_main:a
schedule clear endless_main:b
schedule clear endless_main:c
schedule function endless_main:0 1t append
schedule function endless_main:3 1t append
schedule function endless_main:4 1t append
schedule function endless_main:5 1t append
say endless: resumed. Its load operation runs again at the next tick.
