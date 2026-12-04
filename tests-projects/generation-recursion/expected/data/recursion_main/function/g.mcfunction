execute if data storage recursion:main {Stopped:"60cd5fd8114da4ba"} run return 0
function recursion_main:j with storage recursion:main
data remove storage recursion:main SavedMaxSequenceLength
execute if score #kgvl kgvl.recursion_0 matches 0 run function recursion_main:h
function recursion_main:i
