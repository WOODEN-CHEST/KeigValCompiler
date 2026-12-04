data modify storage fibonacci:main Stopped set value "963110a297b54bf8"
data modify storage fibonacci:main StoppedBy set value "kill"
function fibonacci_main:d
schedule function fibonacci_main:f 1t append
