execute if data storage recursion:main {Stopped:"3bfdacd5b4673c7c"} run return 0
function recursion_main:i with storage recursion:main
data remove storage recursion:main SavedMaxSequenceLength
execute if score #kgvl kgvl.recursion_A matches 0 run function recursion_main:g
function recursion_main:h
