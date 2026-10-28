import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.io.IOException;
import java.util.List;

public class conf {
    public static void main(String[] args) throws IOException {
        Path csvFails = Path.of("C:/Users/gvair/Desktop/jeffry/TestaAnkete/fails.csv");

        List<String[]> anketa = Files.readAllLines(csvFails, StandardCharsets.UTF_8)
                .stream()
                .filter(rinda -> !rinda.isBlank())
                // Tavā failā lauki ir atdalīti ar komatu.
                .map(rinda -> rinda.split(",\\s*", -1))
                .toList();

        for (int i = 0; i < anketa.size(); i++) {
            String[] kolonnas = anketa.get(i);
            if (kolonnas.length < 5) {
                System.out.printf("Rindā %d atrastas tikai %d kolonnas (vajag 5).%n", i + 1, kolonnas.length);
                continue;
            }

            String jautajums = kolonnas[0].trim();
            String variantsA = kolonnas[1].trim();
            String variantsB = kolonnas[2].trim();
            String variantsC = kolonnas[3].trim();
            String variantsD = kolonnas[4].trim();

            System.out.println(jautajums);
            System.out.println("A: " + variantsA);
            System.out.println("B: " + variantsB);
            System.out.println("C: " + variantsC);
            System.out.println("D: " + variantsD);
            System.out.println();
        }
    }
}
