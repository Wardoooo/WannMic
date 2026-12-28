cmake_minimum_required(VERSION 3.16)
project(WannMic LANGUAGES CXX)

add_executable(wannmic main.cpp)
target_compile_features(wannmic PRIVATE cxx_std_20)
target_link_libraries(wannmic PRIVATE ole32 avrt)

if(MSVC)
  target_compile_options(wannmic PRIVATE /W4 /O2)
else()
  target_compile_options(wannmic PRIVATE -Wall -Wextra -O2)
endif()
