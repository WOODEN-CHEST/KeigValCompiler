execute if data storage fibonacci:main {Stopped:"963110a297b54bf8"} run return 0
function fibonacci_main:c with storage fibonacci:main
data remove storage fibonacci:main SavedMaxSequenceLength
execute if score #kgvl kgvl.fibonacci_0 matches 0 run function fibonacci_main:a
function fibonacci_main:b
