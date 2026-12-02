<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:template match="book"><xsl:if test="price &gt; 10">expensive </xsl:if><xsl:choose><xsl:when test="@year &lt; 1990">old</xsl:when><xsl:when test="@year = 2005">mid</xsl:when><xsl:otherwise>new</xsl:otherwise></xsl:choose><xsl:text>
</xsl:text></xsl:template>
<xsl:template match="note"/>
</xsl:stylesheet>
