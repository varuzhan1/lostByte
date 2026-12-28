FROM eclipse-temurin:21-jre
WORKDIR /app
COPY target/arena-0.1.0.jar arena.jar
USER 10001
ENTRYPOINT ["java","-jar","arena.jar"]
