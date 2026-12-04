execute if data storage cleanup:main {Stopped:"b0e861c236ada264"} run return 0
function cleanup_main:8 with storage cleanup:main
data remove storage cleanup:main SavedMaxSequenceLength
execute if score #kgvl kgvl.cleanup_0 matches 0 run function cleanup_main:6
function cleanup_main:7
