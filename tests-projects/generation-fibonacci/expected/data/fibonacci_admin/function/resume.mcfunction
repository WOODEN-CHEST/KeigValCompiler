data remove storage fibonacci:main Stopped
data remove storage fibonacci:main StoppedBy
schedule clear fibonacci_main:e
schedule clear fibonacci_main:f
schedule clear fibonacci_main:g
schedule function fibonacci_main:0 1t append
schedule function fibonacci_main:7 1t append
schedule function fibonacci_main:8 1t append
schedule function fibonacci_main:9 1t append
say fibonacci: resumed. Its load operation runs again at the next tick.
