execute if data storage endless:main {Stopped:"250223fcffdb60a4"} run return 0
function endless_main:8 with storage endless:main
data remove storage endless:main SavedMaxSequenceLength
execute if score #kgvl kgvl.endless_0 matches 0 run function endless_main:6
function endless_main:7
