execute if data storage longloop:main {Stopped:"a7cf5dd7b2f6b580"} run return 0
function longloop_main:8 with storage longloop:main
data remove storage longloop:main SavedMaxSequenceLength
execute if score #kgvl kgvl.longloop_0 matches 0 run function longloop_main:6
function longloop_main:7
