function cleanup_main:9
data modify storage cleanup:main Stopped set value "1f00adb4026c3218"
data modify storage cleanup:main StoppedBy set value "stop"
say cleanup: stopped. It stays stopped until "function cleanup_admin:resume" runs.
