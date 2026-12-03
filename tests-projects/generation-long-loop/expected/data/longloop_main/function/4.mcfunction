execute if data storage longloop:main {Stopped:"16aeebac2fbbbe6b"} run return 0
function longloop_main:7 with storage longloop:main
data remove storage longloop:main SavedMaxSequenceLength
execute if score #kgvl kgvl.longloop_2 matches 0 run function longloop_main:5
function longloop_main:6
