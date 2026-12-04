execute if data storage recursion:main {Stopped:"d45a37eff2f1c411"} run return 0
function recursion_main:j with storage recursion:main
data remove storage recursion:main SavedMaxSequenceLength
execute if score #kgvl kgvl.recursion_0 matches 0 run function recursion_main:h
function recursion_main:i
