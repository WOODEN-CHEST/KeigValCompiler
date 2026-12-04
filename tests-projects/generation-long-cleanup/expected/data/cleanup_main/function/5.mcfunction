execute if data storage cleanup:main {Stopped:"1f00adb4026c3218"} run return 0
function cleanup_main:8 with storage cleanup:main
data remove storage cleanup:main SavedMaxSequenceLength
execute if score #kgvl kgvl.cleanup_0 matches 0 run function cleanup_main:6
function cleanup_main:7
