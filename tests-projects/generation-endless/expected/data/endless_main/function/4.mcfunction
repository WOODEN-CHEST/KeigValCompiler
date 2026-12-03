execute if data storage endless:main {Stopped:"ff8c8a05205b657d"} run return 0
function endless_main:7 with storage endless:main
data remove storage endless:main SavedMaxSequenceLength
execute if score #kgvl kgvl.endless_1 matches 0 run function endless_main:5
function endless_main:6
