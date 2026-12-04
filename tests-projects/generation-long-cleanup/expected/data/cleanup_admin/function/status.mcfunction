execute if data storage cleanup:main {Stopped:"1f00adb4026c3218"} run tellraw @s ["","cleanup: stopped by ",{storage:"cleanup:main",nbt:"StoppedBy",interpret:true},", build ","1f00adb4026c3218"]
execute if data storage cleanup:main {Stopped:"1f00adb4026c3218"} run return 2
tellraw @s ["","cleanup: ended, build ","1f00adb4026c3218"]
return 0
