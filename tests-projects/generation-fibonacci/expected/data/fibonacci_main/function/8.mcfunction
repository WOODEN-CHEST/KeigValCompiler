execute if data storage fibonacci:main {Stopped:"b92d174970e5c5c9"} run return 0
function fibonacci_main:b with storage fibonacci:main
data remove storage fibonacci:main SavedMaxSequenceLength
execute if score #kgvl kgvl.fibonacci_b matches 0 run function fibonacci_main:9
function fibonacci_main:a
