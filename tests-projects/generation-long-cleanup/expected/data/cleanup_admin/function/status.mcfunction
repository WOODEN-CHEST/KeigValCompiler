execute if data storage cleanup:main {Stopped:"b0e861c236ada264"} run tellraw @s ["","cleanup: stopped by ",{storage:"cleanup:main",nbt:"StoppedBy",interpret:true},", build ","b0e861c236ada264"]
execute if data storage cleanup:main {Stopped:"b0e861c236ada264"} run return 2
tellraw @s ["","cleanup: ended, build ","b0e861c236ada264"]
return 0
