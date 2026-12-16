package com.tcms.demo;

import jakarta.persistence.EntityManager;
import java.sql.Connection;
import java.sql.SQLException;
import org.springframework.stereotype.Service;

@Service
class WidgetService {

    private static final String COUNT = """
            SELECT count(*) FROM widget
            """;

    private final EntityManager entities;

    WidgetService(EntityManager entities) {
        this.entities = entities;
    }

    Object count() {
        return entities.createNativeQuery(COUNT).getSingleResult();
    }

    Object named(String name) {
        String sql = "SELECT id FROM widget " + "WHERE name = :name";
        return entities
                .createNativeQuery(sql)
                .setParameter("name", name)
                .getResultList();
    }

    Object jpql() {
        return entities.createQuery("SELECT w FROM WidgetEntity w").getResultList();
    }

    Object formatted(String column) {
        return entities.createNativeQuery("""
                SELECT %s FROM widget
                """.formatted(column)).getResultList();
    }

    void tag(Connection connection, String query) throws SQLException {
        connection.prepareStatement(query).execute();
    }
}
